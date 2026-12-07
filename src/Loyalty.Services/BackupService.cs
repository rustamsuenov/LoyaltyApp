using Loyalty.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Services;

public sealed class BackupService(IDbContextFactory<LoyaltyDbContext> factory, DatabaseGate gate, AccessService access, TimeProvider clock)
{
    public async Task<string> CreateBackupAsync(string directory)
    {
        using var lease = await gate.EnterAsync();
        await using var db = await factory.CreateDbContextAsync(); var actor = await access.RequireAsync(db, true);
        string path = await DatabaseMaintenance.SnapshotAsync(db.Database.GetDbConnection().ConnectionString, directory, "manual");
        db.AuditEntries.Add(new Loyalty.Core.Models.AuditEntry { Timestamp = clock.GetUtcNow().UtcDateTime, Actor = actor.Login, Action = "Создана проверенная резервная копия: " + path });
        await db.SaveChangesAsync(); return path;
    }
    public async Task<string> RestoreAsync(string backupPath, string livePath)
    {
        using var lease = await gate.EnterAsync();
        await using (var db = await factory.CreateDbContextAsync()) { await access.RequireAsync(db, true); }
        string emergency = await DatabaseMaintenance.RestoreAsync(backupPath, livePath, access.CurrentName);
        access.Logout(); return emergency;
    }
}
