namespace Simnac.Instalador;

/// <summary>
/// Localiza o executável instalado do Simnac (<c>Simnac.App.exe</c>) após a execução do Velopack,
/// permitindo abrir o aplicativo somente quando o usuário clicar em "Abrir Simnac".
/// </summary>
public static class ExecutavelInstalado
{
    public const string NomeExecutavel = "Simnac.App.exe";

    public static string? Localizar(string? diretorioLocalAppData = null)
    {
        string baseLocal = string.IsNullOrWhiteSpace(diretorioLocalAppData)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : diretorioLocalAppData;

        if (string.IsNullOrWhiteSpace(baseLocal))
        {
            return null;
        }

        string[] candidatos =
        [
            Path.Combine(baseLocal, "Simnac", "current", NomeExecutavel),
            Path.Combine(baseLocal, "Simnac", NomeExecutavel),
            Path.Combine(baseLocal, "Programs", "Simnac", NomeExecutavel)
        ];

        foreach (string candidato in candidatos)
        {
            if (File.Exists(candidato))
            {
                return candidato;
            }
        }

        return null;
    }
}
