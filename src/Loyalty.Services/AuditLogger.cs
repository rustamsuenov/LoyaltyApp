using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Loyalty.Services;

public static class AuditLogger
{
    private static readonly object Sync = new();
    public static ILogger ErrorLogger { get; set; } = NullLogger.Instance;
    public static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Loyalty", "audit_data.sys");

    public static void Log(string action, string details)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogFilePath)!);
                File.AppendAllText(LogFilePath, $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}] {action,-15} | {details}\n");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLogger.LogError(ex, "Не удалось записать аудит: {Action}. Изменения БД уже сохранены.", action);
        }
    }
}
