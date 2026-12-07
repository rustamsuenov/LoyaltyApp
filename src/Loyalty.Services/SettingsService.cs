using System.Text.Json;
using Loyalty.Core.Models;
using Loyalty.Data;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Services;

public sealed class SettingsService(IDbContextFactory<LoyaltyDbContext> factory, AccessService access, DatabaseGate gate, TimeProvider clock)
{
    public async Task<Settings> GetAsync()
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db);
        return await db.Settings.AsNoTracking().SingleAsync();
    }
    public async Task SaveAsync(decimal earnPercent, decimal redeemPercent, int? expiryDays, int offsetMinutes)
    {
        LoyaltyCalculationService.ValidatePercent(earnPercent); LoyaltyCalculationService.ValidatePercent(redeemPercent);
        if (expiryDays is < 1 or > 36500) throw new ArgumentException("Срок: от 1 до 36500 дней.");
        if (offsetMinutes is < -720 or > 840 || offsetMinutes % 15 != 0) throw new ArgumentException("Некорректный часовой пояс.");
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, true);
        var old = await db.Settings.SingleAsync();
        string directory = Path.Combine(Path.GetDirectoryName(db.Database.GetDbConnection().DataSource)!, "Backups");
        await DatabaseMaintenance.SnapshotAsync(db.Database.GetDbConnection().ConnectionString, directory, "rules");
        string before = JsonSerializer.Serialize(old);
        old.EarnPercent = earnPercent; old.MaxRedeemPercent = redeemPercent; old.ExpirationDays = expiryDays; old.UtcOffsetMinutes = offsetMinutes;
        db.SettingsChanges.Add(new SettingsChange { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = actor.Login, BeforeJson = before, AfterJson = JsonSerializer.Serialize(old), Summary = $"Начисление {earnPercent}%; списание до {redeemPercent}%; срок {(expiryDays?.ToString() ?? "бессрочно")}; UTC {offsetMinutes / 60m:+0.##;-0.##;0}" });
        await db.SaveChangesAsync();
    }
    public async Task<List<SettingsChange>> HistoryAsync()
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db, true);
        return await db.SettingsChanges.AsNoTracking().OrderByDescending(x => x.Id).Take(500).ToListAsync();
    }
    public async Task<List<AuditEntry>> AuditAsync()
    {
        using var lease = await gate.EnterAsync(); await using var db = await factory.CreateDbContextAsync(); await access.RequireAsync(db, true);
        return await db.AuditEntries.AsNoTracking().OrderByDescending(x => x.Id).Take(1000).ToListAsync();
    }
}
