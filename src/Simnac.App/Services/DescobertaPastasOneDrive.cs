using Microsoft.Win32;
using Simnac.Core.Services;

namespace Simnac.App.Services;

/// <summary>
/// Descobre pastas sincronizadas da equipe no OneDrive / SharePoint inspecionando variáveis de ambiente
/// e chaves do registro do Windows, validando a estrutura esperada do Simnac.
/// </summary>
public static class DescobertaPastasOneDrive
{
    private static readonly string[] SubpastasEsperadas =
    [
        TeamSyncService.PastaBaseMensal,
        TeamSyncService.PastaConsultas,
        TeamSyncService.PastaConsolidado,
        TeamSyncService.PastaAtualizacoes
    ];

    /// <summary>
    /// Verifica se o diretório informado possui a estrutura reconhecida da pasta compartilhada do Simnac.
    /// </summary>
    public static bool PossuiEstruturaReconhecida(string? caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho) || !Directory.Exists(caminho))
        {
            return false;
        }

        int encontradas = SubpastasEsperadas.Count(sub => Directory.Exists(Path.Combine(caminho, sub)));
        return encontradas >= 2;
    }

    /// <summary>
    /// Retorna todas as pastas candidatas encontradas nos diretórios raiz do OneDrive (até 3 níveis).
    /// </summary>
    public static IReadOnlyList<string> DescobrirPastasEquipe()
    {
        var raizes = ObterRaizesOneDrive();
        var encontradas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string raiz in raizes)
        {
            ProcurarRecursivo(raiz, profundidadeAtual: 0, profundidadeMaxima: 3, encontradas);
        }

        return encontradas.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<string> ObterRaizesOneDrive()
    {
        var raizes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string varNome in new[] { "OneDriveCommercial", "OneDrive", "OneDriveConsumer" })
        {
            string? valor = Environment.GetEnvironmentVariable(varNome);
            if (!string.IsNullOrWhiteSpace(valor) && Directory.Exists(valor))
            {
                raizes.Add(valor);
            }
        }

        // Inspeciona o registro do Windows para contas corporativas do OneDrive.
        if (OperatingSystem.IsWindows())
        {
            try
            {
                using RegistryKey? accountsKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\OneDrive\Accounts");
                if (accountsKey is not null)
                {
                    foreach (string subNome in accountsKey.GetSubKeyNames())
                    {
                        using RegistryKey? subKey = accountsKey.OpenSubKey(subNome);
                        string? userFolder = subKey?.GetValue("UserFolder") as string;
                        if (!string.IsNullOrWhiteSpace(userFolder) && Directory.Exists(userFolder))
                        {
                            raizes.Add(userFolder);
                        }
                    }
                }
            }
            catch
            {
                // Ignora se o registro não estiver acessível.
            }
        }

        // Também verifica pastas OneDrive diretamente sob o perfil do usuário.
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile) && Directory.Exists(userProfile))
        {
            try
            {
                foreach (string dir in Directory.EnumerateDirectories(userProfile, "OneDrive*", SearchOption.TopDirectoryOnly))
                {
                    raizes.Add(dir);
                }
            }
            catch
            {
                // Ignora pastas sem permissão.
            }
        }

        return raizes.ToList();
    }

    private static void ProcurarRecursivo(
        string diretorioAtual,
        int profundidadeAtual,
        int profundidadeMaxima,
        HashSet<string> encontradas)
    {
        if (PossuiEstruturaReconhecida(diretorioAtual))
        {
            encontradas.Add(Path.GetFullPath(diretorioAtual));
            return;
        }

        if (profundidadeAtual >= profundidadeMaxima)
        {
            return;
        }

        try
        {
            foreach (string sub in Directory.EnumerateDirectories(diretorioAtual))
            {
                string nome = Path.GetFileName(sub);
                if (nome.StartsWith('.') || nome.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ProcurarRecursivo(sub, profundidadeAtual + 1, profundidadeMaxima, encontradas);
            }
        }
        catch
        {
            // Ignora diretórios sem permissão ou placeholders indisponíveis.
        }
    }
}
