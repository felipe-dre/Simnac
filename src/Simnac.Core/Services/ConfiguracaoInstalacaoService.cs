using System.Text.Json;
using System.Text.Json.Nodes;
using Simnac.Core.Data;

namespace Simnac.Core.Services;

/// <summary>
/// Persiste a configuração inicial escolhida no assistente de instalação em <c>settings.json</c>
/// (pasta da equipe, base mensal compartilhada e feed de atualizações), preservando demais preferências.
/// </summary>
public static class ConfiguracaoInstalacaoService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string ObterCaminhoSettingsPadrao()
    {
        return Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "settings.json");
    }

    public static void AplicarConfiguracaoInicial(
        string? pastaCompartilhadaEquipe,
        string? caminhoSettings = null)
    {
        string destino = string.IsNullOrWhiteSpace(caminhoSettings)
            ? ObterCaminhoSettingsPadrao()
            : caminhoSettings;

        string? dir = Path.GetDirectoryName(destino);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        JsonObject root = CarregarOuCriarJson(destino);
        string pastaLimpa = pastaCompartilhadaEquipe?.Trim() ?? string.Empty;

        root["PastaCompartilhadaEquipe"] = pastaLimpa;
        root["ConfiguracaoInicialConcluida"] = true;

        if (!string.IsNullOrWhiteSpace(pastaLimpa) && Directory.Exists(pastaLimpa))
        {
            string pastaBase = Path.Combine(pastaLimpa, TeamSyncService.PastaBaseMensal);
            string? baseMaisRecente = ArquivoBaseMensal.LocalizarMaisRecenteNoDiretorio(pastaBase);
            if (!string.IsNullOrWhiteSpace(baseMaisRecente))
            {
                root["CaminhoBaseSimples"] = baseMaisRecente;
            }

            string pastaAtualizacoes = Path.Combine(pastaLimpa, TeamSyncService.PastaAtualizacoes);
            if (File.Exists(Path.Combine(pastaAtualizacoes, "releases.win.json"))
                || File.Exists(Path.Combine(pastaAtualizacoes, "RELEASES")))
            {
                root["OrigemAtualizacaoApp"] = pastaAtualizacoes;
            }
        }

        File.WriteAllText(destino, root.ToJsonString(JsonOptions));
    }

    private static JsonObject CarregarOuCriarJson(string caminho)
    {
        if (File.Exists(caminho))
        {
            try
            {
                string texto = File.ReadAllText(caminho);
                if (JsonNode.Parse(texto) is JsonObject obj)
                {
                    return obj;
                }
            }
            catch
            {
                // Se o arquivo estiver inválido, recria um objeto limpo.
            }
        }

        return new JsonObject();
    }
}
