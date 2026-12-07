namespace Loyalty.Core.Models;

public sealed class Settings
{
    // Одна строка настроек на локальный магазин.
    public int Id { get; private set; } = 1;
    public decimal MaxRedeemPercent { get; set; } = 100m;
    public int? ExpirationDays { get; set; }
    public int UtcOffsetMinutes { get; set; } = 300;
    public decimal EarnPercent { get; set; } = 3m;

    // Относительный путь разрешается относительно каталога данных приложения.
    public string BackupDirectory { get; set; } = "Backups";
    public DateTime? LastSuccessfulAutomaticBackupUtc { get; set; }
}
