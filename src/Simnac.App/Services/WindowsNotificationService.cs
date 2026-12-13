using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Simnac.App.Services;

/// <summary>
/// Envia notificações nativas do Windows 11 (Toast via Windows App SDK, compatível com Unpackaged)
/// e destaca suavemente o ícone na barra de tarefas quando a fila termina ou solicita verificação humana (captcha).
/// Autor: Felipe S — 2026-12-13
/// </summary>
public sealed class WindowsNotificationService
{
    private bool _registrado;
    private bool _indisponivel;

    public void Inicializar()
    {
        if (_registrado || _indisponivel)
        {
            return;
        }

        try
        {
            AppNotificationManager.Default.Register();
            _registrado = true;
        }
        catch (Exception ex)
        {
            // Em máquinas corporativas muito restritas, a API de toast pode estar bloqueada; mantém fallback visual.
            _indisponivel = true;
            AppServices.Logger.Erro("Notificações Toast do Windows indisponíveis neste ambiente.", ex);
        }
    }

    public void NotificarCaptchaNecessario(string cnpj)
    {
        DestacarJanelaNaBarraDeTarefas();
        EnviarToast(
            titulo: "Verificação de segurança necessária",
            mensagem: $"A Receita Federal solicitou confirmação humana para o CNPJ {cnpj}. Abra o Simnac para continuar a fila.");
    }

    public void NotificarConsultasConcluidas(int processados, int total, TimeSpan duracao)
    {
        DestacarJanelaNaBarraDeTarefas();
        string tempo = FormatarDuracao(duracao);
        EnviarToast(
            titulo: "Consultas na Receita concluídas!",
            mensagem: $"{processados:N0} de {total:N0} empresa(s) finalizada(s) em {tempo}. Sua planilha Excel já está pronta para exportar.");
    }

    private void EnviarToast(string titulo, string mensagem)
    {
        try
        {
            Inicializar();
            if (_indisponivel)
            {
                return;
            }

            AppNotification notification = new AppNotificationBuilder()
                .AddText(titulo)
                .AddText(mensagem)
                .BuildNotification();

            AppNotificationManager.Default.Show(notification);
        }
        catch (Exception ex)
        {
            AppServices.Logger.Erro($"Não foi possível exibir notificação '{titulo}'.", ex);
        }
    }

    private static void DestacarJanelaNaBarraDeTarefas()
    {
        try
        {
            nint hwnd = AppServices.MainWindowHandle;
            if (hwnd == 0)
            {
                return;
            }

            var info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                hwnd = hwnd,
                dwFlags = FlashwTray | FlashwTimerNoFg,
                uCount = 5,
                dwTimeout = 0
            };

            _ = FlashWindowEx(ref info);
        }
        catch
        {
            // Ignora falha silenciosa de Win32.
        }
    }

    private static string FormatarDuracao(TimeSpan duracao)
    {
        if (duracao.TotalHours >= 1)
            return $"{(int)duracao.TotalHours}h {duracao.Minutes:D2}min";
        if (duracao.TotalMinutes >= 1)
            return $"{duracao.Minutes}min {duracao.Seconds:D2}s";
        return $"{Math.Max(1, (int)Math.Round(duracao.TotalSeconds))}s";
    }

    private const uint FlashwTray = 0x00000002;
    private const uint FlashwTimerNoFg = 0x0000000C;

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO
    {
        public uint cbSize;
        public nint hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
}
