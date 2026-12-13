using System.Diagnostics;
using Simnac.Core.Interfaces;
using Simnac.Core.Models;

namespace Simnac.Core.Services;

/// <summary>
/// Orquestra o pipeline completo das Camadas 1 e 2:
/// 1) Importa e deduplica os CNPJs do arquivo de entrada;
/// 2) Cruza contra a base pública mensal (Simples.zip / Parquet) via DuckDB.NET;
/// 3) Descarta Lucro Real, Lucro Presumido e MEI;
/// 4) Consulta o cache local SQLite dentro da janela de validade configurada;
/// 5) Enfileira para o motor WebView2 apenas os optantes do Simples (e opcionalmente não encontrados) fora do cache válido.
/// </summary>
public sealed class OrquestradorTriagemService : IOrquestradorTriagemService
{
    private readonly ILoteImporter _importer;
    private readonly ITriagemOfflineService _triagemOffline;
    private readonly ICacheRepository _cacheRepository;

    public OrquestradorTriagemService(
        ILoteImporter importer,
        ITriagemOfflineService triagemOffline,
        ICacheRepository cacheRepository)
    {
        _importer = importer;
        _triagemOffline = triagemOffline;
        _cacheRepository = cacheRepository;
    }

    public async Task<ResumoTriagemLote> ExecutarTriagemAsync(
        string caminhoArquivoLote,
        string? caminhoBaseSimples,
        ConsultaQueueSettings configuracoes,
        IProgress<string>? progresso = null,
        CancellationToken cancellationToken = default)
    {
        var cronometro = Stopwatch.StartNew();
        DateTimeOffset agoraUtc = DateTimeOffset.UtcNow;

        await _cacheRepository.InicializarAsync(cancellationToken);

        progresso?.Report("Importando e normalizando CNPJs do lote...");
        ResultadoImportacaoLote importacao = await _importer.ImportarAsync(caminhoArquivoLote, cancellationToken);

        // Camada 1: Triagem offline na base pública (quando informada)
        IReadOnlyDictionary<string, RegistroSimplesOffline> mapaOffline =
            new Dictionary<string, RegistroSimplesOffline>(StringComparer.Ordinal);

        bool usarTriagemOffline = !string.IsNullOrWhiteSpace(caminhoBaseSimples) &&
                                  await _triagemOffline.ValidarBaseAsync(caminhoBaseSimples, cancellationToken);

        if (usarTriagemOffline)
        {
            mapaOffline = await _triagemOffline.ConsultarLoteOfflineAsync(
                caminhoBaseSimples!,
                importacao.EmpresasValidas.Select(e => e.CnpjBasico),
                progresso,
                cancellationToken);
        }

        // Camada 2: Consulta ao cache local SQLite
        progresso?.Report("Verificando histórico no cache local SQLite...");
        IReadOnlyDictionary<string, RegistroCacheEmpresa> mapaCache =
            await _cacheRepository.ObterCachePorCnpjsAsync(
                importacao.EmpresasValidas.Select(e => e.CnpjCompleto),
                cancellationToken);

        var itensFila = new List<ItemFilaConsulta>(importacao.EmpresasValidas.Count);
        var novosRegistrosCacheOffline = new List<RegistroCacheEmpresa>();

        int optantesSimples = 0;
        int naoEncontrados = 0;
        int descartadosOffline = 0;
        int reaproveitadosCache = 0;
        int pendentesWeb = 0;

        foreach (EmpresaEntrada empresa in importacao.EmpresasValidas)
        {
            // 1) Se há resultado recente e válido no cache local, reaproveita sem reconsultar.
            if (mapaCache.TryGetValue(empresa.CnpjCompleto, out RegistroCacheEmpresa? cache) &&
                cache.EstaValido(agoraUtc, configuracoes.DiasValidadeCache))
            {
                reaproveitadosCache++;
                itensFila.Add(new ItemFilaConsulta(
                    Id: 0,
                    LoteId: 0,
                    CnpjCompleto: empresa.CnpjCompleto,
                    CnpjBasico: empresa.CnpjBasico,
                    RazaoSocial: empresa.RazaoSocial ?? cache.RazaoSocial,
                    StatusFila: StatusItemFila.IgnoradoPeloCache,
                    StatusSimples: cache.StatusSimples,
                    StatusIbsCbs: cache.StatusIbsCbs,
                    Tentativas: 0,
                    MensagemErro: null,
                    AtualizadoEmUtc: agoraUtc,
                    Detalhes: cache.Detalhes));
                continue;
            }

            // 2) Se a triagem offline está ativa, classifica via base pública da Receita Federal.
            if (usarTriagemOffline)
            {
                if (mapaOffline.TryGetValue(empresa.CnpjBasico, out RegistroSimplesOffline? registroOffline))
                {
                    StatusSimplesNacional statusOffline = registroOffline.ClassificarStatus();
                    if (statusOffline is StatusSimplesNacional.NaoOptante or StatusSimplesNacional.Mei)
                    {
                        descartadosOffline++;
                        novosRegistrosCacheOffline.Add(new RegistroCacheEmpresa(
                            CnpjCompleto: empresa.CnpjCompleto,
                            CnpjBasico: empresa.CnpjBasico,
                            RazaoSocial: empresa.RazaoSocial,
                            StatusSimples: statusOffline,
                            StatusIbsCbs: StatusRegimeIbsCbs.NaoAplicavel,
                            Origem: OrigemResultado.TriagemOffline,
                            UltimaVerificacaoUtc: agoraUtc,
                            Observacao: "Descartado na triagem offline (Simples.zip/Parquet)."));

                        itensFila.Add(new ItemFilaConsulta(
                            Id: 0,
                            LoteId: 0,
                            CnpjCompleto: empresa.CnpjCompleto,
                            CnpjBasico: empresa.CnpjBasico,
                            RazaoSocial: empresa.RazaoSocial,
                            StatusFila: StatusItemFila.DescartadoNaTriagem,
                            StatusSimples: statusOffline,
                            StatusIbsCbs: StatusRegimeIbsCbs.NaoAplicavel,
                            Tentativas: 0,
                            MensagemErro: null,
                            AtualizadoEmUtc: agoraUtc));
                        continue;
                    }

                    // Optante pelo Simples: precisa ir ao portal para verificar IBS/CBS pelo Regime Regular.
                    optantesSimples++;
                    pendentesWeb++;
                    itensFila.Add(new ItemFilaConsulta(
                        Id: 0,
                        LoteId: 0,
                        CnpjCompleto: empresa.CnpjCompleto,
                        CnpjBasico: empresa.CnpjBasico,
                        RazaoSocial: empresa.RazaoSocial,
                        StatusFila: StatusItemFila.Pendente,
                        StatusSimples: StatusSimplesNacional.OptanteSimples,
                        StatusIbsCbs: StatusRegimeIbsCbs.NaoVerificado,
                        Tentativas: 0,
                        MensagemErro: null,
                        AtualizadoEmUtc: agoraUtc));
                    continue;
                }

                // Não encontrado na base mensal (possível abertura recente ou defasagem do arquivo).
                naoEncontrados++;
                if (configuracoes.ConsultarNaoEncontradosNaBaseOffline)
                {
                    pendentesWeb++;
                    itensFila.Add(new ItemFilaConsulta(
                        Id: 0,
                        LoteId: 0,
                        CnpjCompleto: empresa.CnpjCompleto,
                        CnpjBasico: empresa.CnpjBasico,
                        RazaoSocial: empresa.RazaoSocial,
                        StatusFila: StatusItemFila.Pendente,
                        StatusSimples: StatusSimplesNacional.NaoEncontradoNaBaseOffline,
                        StatusIbsCbs: StatusRegimeIbsCbs.NaoVerificado,
                        Tentativas: 0,
                        MensagemErro: null,
                        AtualizadoEmUtc: agoraUtc));
                }
                else
                {
                    descartadosOffline++;
                    itensFila.Add(new ItemFilaConsulta(
                        Id: 0,
                        LoteId: 0,
                        CnpjCompleto: empresa.CnpjCompleto,
                        CnpjBasico: empresa.CnpjBasico,
                        RazaoSocial: empresa.RazaoSocial,
                        StatusFila: StatusItemFila.DescartadoNaTriagem,
                        StatusSimples: StatusSimplesNacional.NaoEncontradoNaBaseOffline,
                        StatusIbsCbs: StatusRegimeIbsCbs.NaoVerificado,
                        Tentativas: 0,
                        MensagemErro: null,
                        AtualizadoEmUtc: agoraUtc));
                }

                continue;
            }

            // Sem base offline configurada: envia tudo que não estava no cache válido para a fila web.
            pendentesWeb++;
            itensFila.Add(new ItemFilaConsulta(
                Id: 0,
                LoteId: 0,
                CnpjCompleto: empresa.CnpjCompleto,
                CnpjBasico: empresa.CnpjBasico,
                RazaoSocial: empresa.RazaoSocial,
                StatusFila: StatusItemFila.Pendente,
                StatusSimples: StatusSimplesNacional.Desconhecido,
                StatusIbsCbs: StatusRegimeIbsCbs.NaoVerificado,
                Tentativas: 0,
                MensagemErro: null,
                AtualizadoEmUtc: agoraUtc));
        }

        if (novosRegistrosCacheOffline.Count > 0)
        {
            await _cacheRepository.SalvarCacheEmLoteAsync(novosRegistrosCacheOffline, cancellationToken);
        }

        var loteModelo = new LoteProcessamento(
            Id: 0,
            NomeArquivoOrigem: Path.GetFileName(caminhoArquivoLote),
            CriadoEmUtc: agoraUtc,
            TotalImportados: importacao.EmpresasValidas.Count,
            TotalDescartadosOffline: descartadosOffline,
            TotalAtendidosPeloCache: reaproveitadosCache,
            TotalEnfileiradosWeb: pendentesWeb);

        long loteId = await _cacheRepository.CriarLoteComItensAsync(loteModelo, itensFila, cancellationToken);
        cronometro.Stop();

        progresso?.Report($"Lote #{loteId} salvo: {pendentesWeb:N0} CNPJs na fila do WebView2.");

        return new ResumoTriagemLote(
            Lote: loteModelo with { Id = loteId },
            Importacao: importacao,
            OptantesSimplesNaBase: optantesSimples,
            NaoEncontradosNaBase: naoEncontrados,
            DescartadosNaoOptantesOuMei: descartadosOffline,
            ReaproveitadosDoCache: reaproveitadosCache,
            PendentesParaWebView: pendentesWeb,
            TempoTriagemOffline: cronometro.Elapsed);
    }
}
