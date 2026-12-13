using System.Text.Json;
using Simnac.Core.Data;
using Simnac.Core.Models;
using Simnac.Core.Services;

namespace Simnac.App.Services;

/// <summary>
/// Modelo persistido localmente em settings.json no perfil do usuário.
/// </summary>
public sealed class AppUserSettings
{
    public string CaminhoBaseSimples { get; set; } = string.Empty;
    public int DiasValidadeCache { get; set; } = 30;
    public int PausaMinimaSegundos { get; set; } = 3;
    public int PausaMaximaSegundos { get; set; } = 7;
    public bool ConsultarNaoEncontradosNaBaseOffline { get; set; } = true;
    public bool LimparCookieHttp431 { get; set; } = true;
    public bool AlertaSonoroCaptcha { get; set; } = true;
    public string TemaAplicacao { get; set; } = "Default";
    public string OrigemAtualizacaoApp { get; set; } = "https://github.com/felipe-dre/Simnac";
    public string PastaCompartilhadaEquipe { get; set; } = string.Empty;
    public bool ConfiguracaoInicialConcluida { get; set; }
    public ExportacaoColunasConfig ColunasExportacao { get; set; } = new();

    public ConsultaQueueSettings ParaQueueSettings() => new()
    {
        DiasValidadeCache = DiasValidadeCache,
        PausaMinimaSegundos = PausaMinimaSegundos,
        PausaMaximaSegundos = PausaMaximaSegundos,
        ConsultarNaoEncontradosNaBaseOffline = ConsultarNaoEncontradosNaBaseOffline
    };
}

/// <summary>
/// Persiste preferências operacionais em %LOCALAPPDATA%\Simnac\settings.json.
/// </summary>
public sealed class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _caminhoArquivo;

    public AppUserSettings Atual { get; private set; } = new();

    public AppSettingsService(string? caminhoArquivo = null)
    {
        _caminhoArquivo = string.IsNullOrWhiteSpace(caminhoArquivo)
            ? Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "settings.json")
            : caminhoArquivo;

        Carregar();
    }

    public void Carregar()
    {
        try
        {
            if (File.Exists(_caminhoArquivo))
            {
                string json = File.ReadAllText(_caminhoArquivo);
                AppUserSettings? loaded = JsonSerializer.Deserialize<AppUserSettings>(json);
                if (loaded is not null)
                {
                    Atual = loaded;
                }
            }
        }
        catch
        {
            Atual = new AppUserSettings();
        }
    }

    public void Salvar(AppUserSettings configuracoes)
    {
        Atual = configuracoes;
        string? dir = Path.GetDirectoryName(_caminhoArquivo);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(configuracoes, JsonOptions);
        File.WriteAllText(_caminhoArquivo, json);
    }
}
