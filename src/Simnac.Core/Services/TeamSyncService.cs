using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Serviço de sincronização compartilhada entre usuários via pasta do SharePoint sincronizada pelo OneDrive.
///
/// Arquitetura à prova de conflitos do OneDrive:
/// - O banco SQLite (simnac.db) permanece SEMPRE local em cada PC (%LOCALAPPDATA%\Simnac\).
/// - Novas consultas são gravadas em consultas\ como arquivos JSONL imutáveis com timestamp + usuário + hash.
/// - Na abertura do app e ao concluir lotes, o serviço importa arquivos novos (Last-Write-Wins) e
///   executa consolidação frequente gerando um novo snapshot imutável em consolidado\, limpando os deltas absorvidos.
///
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed partial class TeamSyncService : ITeamSyncService
{
    public const string PastaBaseMensal = "base_mensal";
    public const string PastaConsultas = "consultas";
    public const string PastaConsolidado = "consolidado";
    public const string PastaAtualizacoes = "atualizacoes";

    private const int MinimoArquivosParaConsolidacaoAutomatica = 3;
    private static readonly TimeSpan IdadeMinimaSegurancaPadrao = TimeSpan.FromMinutes(2);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ICacheRepository _cacheRepository;

    public TeamSyncService(ICacheRepository cacheRepository)
    {
        _cacheRepository = cacheRepository;
    }

    public void InicializarEstruturaCompartilhada(string pastaRaizCompartilhada)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada))
        {
            throw new ArgumentException("Informe o caminho da pasta compartilhada.", nameof(pastaRaizCompartilhada));
        }

        Directory.CreateDirectory(pastaRaizCompartilhada);
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaBaseMensal));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaConsultas));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaConsolidado));
        Directory.CreateDirectory(Path.Combine(pastaRaizCompartilhada, PastaAtualizacoes));

        string leiaMe = Path.Combine(pastaRaizCompartilhada, "LEIA-ME.txt");
        if (!File.Exists(leiaMe))
        {
            const string conteudo = """
                SIMNAC — PASTA COMPARTILHADA DA EQUIPE (SHAREPOINT / ONEDRIVE)
                ==============================================================

                Esta pasta permite que toda a equipe contábil compartilhe automaticamente:
                - base_mensal\   : Arquivo mensal Simples.zip da Receita Federal (1 pessoa atualiza e todos aproveitam).
                - consultas\     : Lotes recentes consultados por cada pessoa (arquivos únicos por data/hora/usuário).
                - consolidado\   : Base consolidada automaticamente pelo Simnac (evita acúmulo de arquivos).
                - atualizacoes\  : Instalador Simnac-win-Setup.exe e arquivos de atualização automática do app.

                IMPORTANTE:
                - Não renomeie nem edite manualmente os arquivos dentro de 'consultas\' e 'consolidado\'.
                - No OneDrive, mantenha esta pasta sincronizada em cada computador e aponte este caminho no Simnac.
                """;

            File.WriteAllText(leiaMe, conteudo, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
    }

    public async Task<ResultadoPublicacaoEquipe> PublicarConsultasAsync(
        string pastaRaizCompartilhada,
        IEnumerable<RegistroCacheEmpresa> registros,
        string? nomeUsuario = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada) || !Directory.Exists(pastaRaizCompartilhada))
        {
            return new ResultadoPublicacaoEquipe(false, 0, null, "Pasta compartilhada não configurada ou indisponível.");
        }

        List<RegistroCacheEmpresa> lista = registros.ToList();
        if (lista.Count == 0)
        {
            return new ResultadoPublicacaoEquipe(false, 0, null, "Nenhum registro novo para publicar.");
        }

        await _cacheRepository.InicializarAsync(cancellationToken);
        InicializarEstruturaCompartilhada(pastaRaizCompartilhada);

        string pastaConsultas = Path.Combine(pastaRaizCompartilhada, PastaConsultas);
        string usuarioLimpo = SanitizarUsuario(nomeUsuario ?? Environment.UserName);
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        string hash = Guid.NewGuid().ToString("N")[..6];
        string nomeFinal = $"{timestamp}_{usuarioLimpo}_{hash}.jsonl";

        string caminhoFinal = Path.Combine(pastaConsultas, nomeFinal);
        string caminhoTmp = $"{caminhoFinal}.tmp";

        var sb = new StringBuilder(lista.Count * 256);
        foreach (RegistroCacheEmpresa reg in lista)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.AppendLine(JsonSerializer.Serialize(reg, JsonOptions));
        }

        await File.WriteAllTextAsync(caminhoTmp, sb.ToString(), Encoding.UTF8, cancellationToken);
        File.Move(caminhoTmp, caminhoFinal, overwrite: false);

        long tamanho = new FileInfo(caminhoFinal).Length;
        await _cacheRepository.RegistrarArquivoSyncImportadoAsync(nomeFinal, tamanho, cancellationToken);

        return new ResultadoPublicacaoEquipe(
            Publicado: true,
            QuantidadeRegistros: lista.Count,
            CaminhoArquivoGerado: caminhoFinal,
            Mensagem: $"{lista.Count:N0} empresa(s) publicada(s) para a equipe em {nomeFinal}.");
    }

    public async Task<ResultadoSincronizacaoEquipe> SincronizarEConsolidarAsync(
        string pastaRaizCompartilhada,
        bool forcarConsolidacao = false,
        TimeSpan? idadeMinimaSeguranca = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pastaRaizCompartilhada) || !Directory.Exists(pastaRaizCompartilhada))
        {
            return new ResultadoSincronizacaoEquipe(
                0, 0, false, 0, null, null,
                "Pasta compartilhada não configurada ou ainda não sincronizada neste computador.");
        }

        await _cacheRepository.InicializarAsync(cancellationToken);
        InicializarEstruturaCompartilhada(pastaRaizCompartilhada);

        string pastaConsolidado = Path.Combine(pastaRaizCompartilhada, PastaConsolidado);
        string pastaConsultas = Path.Combine(pastaRaizCompartilhada, PastaConsultas);

        // 1) Importa arquivos novos de consolidado\ e consultas\ para o SQLite local (Last-Write-Wins).
        int arquivosImportados = 0;
        int empresasMescladas = 0;

        IEnumerable<FileInfo> arquivosParaLer = EnumerarJsonlOrdenados(pastaConsolidado)
            .Concat(EnumerarJsonlOrdenados(pastaConsultas));

        foreach (FileInfo arquivo in arquivosParaLer)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (await _cacheRepository.ArquivoSyncJaImportadoAsync(arquivo.Name, arquivo.Length, cancellationToken))
            {
                continue;
            }

            List<RegistroCacheEmpresa> registrosArquivo = await LerRegistrosJsonlAsync(arquivo.FullName, cancellationToken);
            if (registrosArquivo.Count > 0)
            {
                empresasMescladas += await _cacheRepository.MesclarCacheMaisRecenteAsync(registrosArquivo, cancellationToken);
            }

            await _cacheRepository.RegistrarArquivoSyncImportadoAsync(arquivo.Name, arquivo.Length, cancellationToken);
            arquivosImportados++;
        }

        // 2) Consolidação frequente segura: gera novo snapshot imutável em consolidado\ e limpa deltas absorvidos.
        TimeSpan margemSeguranca = idadeMinimaSeguranca ?? IdadeMinimaSegurancaPadrao;
        (bool consolidou, int removidos) = await ConsolidarPendentesAsync(
            pastaConsolidado,
            pastaConsultas,
            forcarConsolidacao,
            margemSeguranca,
            cancellationToken);

        // 3) Detecta automaticamente Simples.zip e feed de atualizações compartilhados na mesma pasta.
        string simplesCompartilhado = Path.Combine(pastaRaizCompartilhada, PastaBaseMensal, "Simples.zip");
        string? caminhoBaseMensal = File.Exists(simplesCompartilhado) ? simplesCompartilhado : null;

        string pastaAtualizacoes = Path.Combine(pastaRaizCompartilhada, PastaAtualizacoes);
        bool possuiFeedUpdate = File.Exists(Path.Combine(pastaAtualizacoes, "releases.win.json"))
                             || File.Exists(Path.Combine(pastaAtualizacoes, "RELEASES"));
        string? caminhoAtualizacoes = possuiFeedUpdate ? pastaAtualizacoes : null;

        string resumo = arquivosImportados > 0
            ? $"Sincronizado: {arquivosImportados} arquivo(s) da equipe importado(s) ({empresasMescladas:N0} registro(s) atualizado(s))."
            : "Base local já está sincronizada com a equipe.";

        if (consolidou)
        {
            resumo += $" Consolidação concluída ({removidos} arquivo(s) agrupado(s)).";
        }

        return new ResultadoSincronizacaoEquipe(
            ArquivosImportados: arquivosImportados,
            EmpresasMescladas: empresasMescladas,
            ConsolidacaoExecutada: consolidou,
            ArquivosConsolidadosRemovidos: removidos,
            CaminhoBaseMensalCompartilhada: caminhoBaseMensal,
            CaminhoAtualizacoesCompartilhado: caminhoAtualizacoes,
            Mensagem: resumo);
    }

    private async Task<(bool Executada, int ArquivosRemovidos)> ConsolidarPendentesAsync(
        string pastaConsolidado,
        string pastaConsultas,
        bool forcar,
        TimeSpan margemSeguranca,
        CancellationToken cancellationToken)
    {
        DateTime limiteUtc = DateTime.UtcNow - margemSeguranca;

        List<FileInfo> deltasElegiveis = EnumerarJsonlOrdenados(pastaConsultas)
            .Where(f => forcar || f.LastWriteTimeUtc <= limiteUtc)
            .ToList();

        List<FileInfo> snapshotsExistentes = EnumerarJsonlOrdenados(pastaConsolidado).ToList();

        // Consolida quando forçado, quando há >= 3 deltas elegíveis ou quando há múltiplos snapshots para unificar.
        bool precisaConsolidar = (forcar && (deltasElegiveis.Count > 0 || snapshotsExistentes.Count > 1))
                              || deltasElegiveis.Count >= MinimoArquivosParaConsolidacaoAutomatica
                              || snapshotsExistentes.Count > 1;

        if (!precisaConsolidar)
        {
            return (false, 0);
        }

        // Mescla todos os snapshots atuais + deltas elegíveis mantendo sempre o registro mais recente por CNPJ.
        var mapaConsolidado = new Dictionary<string, RegistroCacheEmpresa>(StringComparer.Ordinal);
        foreach (FileInfo arquivo in snapshotsExistentes.Concat(deltasElegiveis))
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<RegistroCacheEmpresa> registros = await LerRegistrosJsonlAsync(arquivo.FullName, cancellationToken);
            foreach (RegistroCacheEmpresa reg in registros)
            {
                if (!mapaConsolidado.TryGetValue(reg.CnpjCompleto, out RegistroCacheEmpresa? atual)
                    || reg.UltimaVerificacaoUtc >= atual.UltimaVerificacaoUtc)
                {
                    // Preserva detalhes (+ Mais informações) caso o registro mais recente não os possua.
                    DetalhesConsultaPortal? detalhesFinal = reg.Detalhes ?? atual?.Detalhes;
                    string? razaoFinal = !string.IsNullOrWhiteSpace(reg.RazaoSocial) ? reg.RazaoSocial : atual?.RazaoSocial;
                    mapaConsolidado[reg.CnpjCompleto] = reg with { Detalhes = detalhesFinal, RazaoSocial = razaoFinal };
                }
            }
        }

        if (mapaConsolidado.Count == 0)
        {
            return (false, 0);
        }

        // Grava um NOVO arquivo snapshot imutável (nunca sobrescreve arquivo existente no OneDrive).
        string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        string hash = Guid.NewGuid().ToString("N")[..6];
        string nomeNovoSnapshot = $"consolidado_{timestamp}_{hash}.jsonl";
        string caminhoNovo = Path.Combine(pastaConsolidado, nomeNovoSnapshot);
        string caminhoTmp = $"{caminhoNovo}.tmp";

        var sb = new StringBuilder(mapaConsolidado.Count * 256);
        foreach (RegistroCacheEmpresa reg in mapaConsolidado.Values.OrderBy(r => r.CnpjCompleto, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            sb.AppendLine(JsonSerializer.Serialize(reg, JsonOptions));
        }

        await File.WriteAllTextAsync(caminhoTmp, sb.ToString(), Encoding.UTF8, cancellationToken);
        File.Move(caminhoTmp, caminhoNovo, overwrite: false);

        long tamanhoNovo = new FileInfo(caminhoNovo).Length;
        await _cacheRepository.RegistrarArquivoSyncImportadoAsync(nomeNovoSnapshot, tamanhoNovo, cancellationToken);

        // Remove os deltas absorvidos e os snapshots antigos substituídos (falhas de lock do OneDrive são ignoradas com segurança).
        int removidos = 0;
        foreach (FileInfo antigo in deltasElegiveis.Concat(snapshotsExistentes))
        {
            try
            {
                if (File.Exists(antigo.FullName))
                {
                    File.Delete(antigo.FullName);
                    removidos++;
                }
            }
            catch
            {
                // Se o OneDrive estiver sincronizando o arquivo nesse instante, ele será limpo na próxima consolidação.
            }
        }

        return (true, removidos);
    }

    private static IEnumerable<FileInfo> EnumerarJsonlOrdenados(string diretorio)
    {
        if (!Directory.Exists(diretorio))
        {
            return Enumerable.Empty<FileInfo>();
        }

        return new DirectoryInfo(diretorio)
            .EnumerateFiles("*.jsonl", SearchOption.TopDirectoryOnly)
            .OrderBy(f => f.Name, StringComparer.Ordinal);
    }

    private static async Task<List<RegistroCacheEmpresa>> LerRegistrosJsonlAsync(
        string caminhoArquivo,
        CancellationToken cancellationToken)
    {
        var lista = new List<RegistroCacheEmpresa>();
        try
        {
            await using var fs = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(fs, Encoding.UTF8);

            string? linha;
            while ((linha = await reader.ReadLineAsync(cancellationToken)) is not null)
            {
                if (string.IsNullOrWhiteSpace(linha))
                {
                    continue;
                }

                try
                {
                    RegistroCacheEmpresa? reg = JsonSerializer.Deserialize<RegistroCacheEmpresa>(linha, JsonOptions);
                    if (reg is not null)
                    {
                        string cnpjNorm = CnpjNormalizer.Normalizar(reg.CnpjCompleto);
                        if (CnpjNormalizer.PossuiFormatoValido(cnpjNorm))
                        {
                            lista.Add(reg with
                            {
                                CnpjCompleto = cnpjNorm,
                                CnpjBasico = CnpjNormalizer.ExtrairCnpjBasico(cnpjNorm)
                            });
                        }
                    }
                }
                catch
                {
                    // Ignora linha malformada sem interromper a importação dos demais registros.
                }
            }
        }
        catch
        {
            // Arquivo ainda em trânsito/lock pelo OneDrive: será lido na próxima abertura.
        }

        return lista;
    }

    private static string SanitizarUsuario(string usuario)
    {
        string limpo = RegexCaracteresInvalidos().Replace(usuario.Trim().ToUpperInvariant(), "_");
        if (string.IsNullOrWhiteSpace(limpo))
        {
            return "USUARIO";
        }

        return limpo.Length > 16 ? limpo[..16] : limpo;
    }

    [GeneratedRegex(@"[^A-Z0-9_-]+")]
    private static partial Regex RegexCaracteresInvalidos();
}
