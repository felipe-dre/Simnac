namespace Simnac.Core.Data;

/// <summary>
/// Resolve caminhos locais de armazenamento de forma multiplataforma (macOS e Windows),
/// mantendo bancos SQLite fora da pasta de instalação do executável para compatibilidade corporativa.
/// </summary>
public static class SimnacStoragePaths
{
    public const string NomePastaAplicacao = "Simnac";
    public const string NomeArquivoBancoCache = "simnac.db";

    public static string ObterDiretorioDadosUsuario()
    {
        string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(baseDir))
        {
            baseDir = AppContext.BaseDirectory;
        }

        return Path.Combine(baseDir, NomePastaAplicacao);
    }

    public static string ObterCaminhoBancoCache()
    {
        return Path.Combine(ObterDiretorioDadosUsuario(), NomeArquivoBancoCache);
    }

    public static string ObterDiretorioBaseReceita()
    {
        return Path.Combine(ObterDiretorioDadosUsuario(), "base_rfb");
    }

    public static string ObterCaminhoSimplesZipPadrao()
    {
        return Path.Combine(ObterDiretorioBaseReceita(), "Simples.zip");
    }
}
