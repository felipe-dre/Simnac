using System.Globalization;
using Simnac.Core.Data;

namespace Simnac.Core.Services;

/// <summary>
/// Gravador de logs diários em arquivo texto local para diagnóstico operacional no Windows corporativo.
/// </summary>
public sealed class FileLoggerService
{
    private readonly string _logsDirectory;
    private readonly object _syncLock = new();

    public FileLoggerService(string? logsDirectory = null)
    {
        _logsDirectory = string.IsNullOrWhiteSpace(logsDirectory)
            ? Path.Combine(SimnacStoragePaths.ObterDiretorioDadosUsuario(), "logs")
            : logsDirectory;
    }

    public void Info(string mensagem) => Escrever("INFO", mensagem);

    public void Aviso(string mensagem) => Escrever("WARN", mensagem);

    public void Erro(string mensagem, Exception? ex = null)
    {
        string detalhe = ex is null ? mensagem : $"{mensagem} | {ex.GetType().Name}: {ex.Message}";
        Escrever("ERROR", detalhe);
    }

    private void Escrever(string nivel, string mensagem)
    {
        try
        {
            Directory.CreateDirectory(_logsDirectory);
            DateTimeOffset agora = DateTimeOffset.Now;
            string arquivo = Path.Combine(_logsDirectory, $"simnac-{agora:yyyy-MM-dd}.log");
            string linha = string.Format(
                CultureInfo.InvariantCulture,
                "[{0:yyyy-MM-dd HH:mm:ss}] [{1}] {2}{3}",
                agora,
                nivel,
                mensagem,
                Environment.NewLine);

            lock (_syncLock)
            {
                File.AppendAllText(arquivo, linha);
            }
        }
        catch
        {
            // Falhas de disco no log não devem interromper o processamento da fila fiscal.
        }
    }
}
