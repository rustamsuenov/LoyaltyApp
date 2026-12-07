using Loyalty.Core.Enums;
using Loyalty.Core.Models;
using Loyalty.Data;
using Loyalty.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.Sqlite;

#pragma warning disable xUnit1051 // Короткие локальные SQLite-тесты; завершение транзакции проверяется до очистки временной БД.
namespace Loyalty.UnitTests;

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now = new(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}
public sealed class TestStore : IAsyncDisposable, IDbContextFactory<LoyaltyDbContext>
{
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "loyalty-tests-" + Guid.NewGuid().ToString("N"));
    public string PathName => Path.Combine(DirectoryPath, "loyalty.db");
    public TestClock Clock { get; } = new();
    public DatabaseGate Gate { get; } = new();
    public AccessService Access { get; }
    public LoyaltyOperationService Operations { get; }
    public CustomerService Customers { get; }
    public SettingsService Settings { get; }
    public BackupService Backups { get; }
    public TestStore()
    {
        Directory.CreateDirectory(DirectoryPath);
        Access = new(this, Gate, Clock); Operations = new(this, Gate, Access, Clock);
        Customers = new(this, Access, Gate, Clock); Settings = new(this, Access, Gate, Clock); Backups = new(this, Gate, Access, Clock);
    }
    public async Task InitializeAsync()
    {
        await DatabaseMaintenance.InitializeAsync(PathName); await Access.BootstrapAsync("Владелец", "Test-password-123"); await Access.LoginAsync("Владелец", "Test-password-123");
    }
    public LoyaltyDbContext CreateDbContext() => DatabaseMaintenance.OpenContext(PathName);
    public Task<LoyaltyDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    public static string Key() => Guid.NewGuid().ToString("N");
    public async Task<int> Customer() => (await Customers.AddAsync("Тестовый клиент", "+7 (705) 123-45-67")).Id;
    public ValueTask DisposeAsync() { SqliteConnection.ClearAllPools(); Directory.Delete(DirectoryPath, true); return ValueTask.CompletedTask; }
}
public sealed class PublishedAppRegressionTests
{
    [Theory]
    [InlineData(10000, 1, 100)] [InlineData(10000, 3, 300)] [InlineData(10000, 5, 500)] [InlineData(10000, 10, 1000)]
    [InlineData(50, 3, 2)] [InlineData(49, 3, 1)] [InlineData(100, 0, 0)]
    public void Calculation(decimal amount, decimal percent, decimal expected) => Assert.Equal(expected, LoyaltyCalculationService.CalculateEarnAmount(amount, percent));
    [Theory]
    [InlineData(10000, 30, 5000, 3000)] [InlineData(10000, 100, 20000, 10000)] [InlineData(10000, 50, 30, 30)] [InlineData(99.99, 100, 500, 99)] [InlineData(100, 0, 500, 0)]
    public void Limit(decimal purchase, decimal percent, decimal balance, decimal expected) => Assert.Equal(expected, LoyaltyCalculationService.RedemptionLimit(purchase, percent, balance));
    [Fact] public void PhoneNormalization() { Assert.Equal("7051234567", LoyaltyCalculationService.NormalizePhoneNumber("8 (705) 123-45-67")); Assert.False(LoyaltyCalculationService.IsValidPhoneNumber("٧٠٥١٢٣٤٥٦٧")); }
    [Fact] public async Task AtomicEarnRedeemAndDuplicate()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer(); string key = TestStore.Key();
        var first = await s.Operations.EarnBonusesAsync(id, 10000, key); Assert.Equal(first.Id, (await s.Operations.EarnBonusesAsync(id, 10000, key)).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Operations.EarnBonusesAsync(id, 20000, key));
        await s.Operations.RedeemBonusesAsync(id, 100, 1000, TestStore.Key());
        Assert.Equal(200, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
        await using var db = s.CreateDbContext(); Assert.Equal(2, await db.LoyaltyTransactions.CountAsync()); Assert.All(await db.LoyaltyTransactions.ToListAsync(), x => Assert.Equal("Владелец", x.Actor));
    }
    [Fact] public async Task RejectLimitsAndKeepHistoryAtomic()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key()); await s.Settings.SaveAsync(5, 30, null, 300);
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Operations.RedeemBonusesAsync(id, 301, 10000, TestStore.Key()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Operations.RedeemBonusesAsync(id, 100, 100, TestStore.Key()));
        await Assert.ThrowsAsync<ArgumentException>(() => s.Operations.RedeemBonusesAsync(id, -1, 100, TestStore.Key()));
        await Assert.ThrowsAsync<ArgumentException>(() => s.Operations.EarnBonusesAsync(id, 1.001m, TestStore.Key()));
        Assert.Equal(300, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        await using var db = s.CreateDbContext(); Assert.Single(await db.LoyaltyTransactions.ToListAsync());
    }
    [Fact] public async Task ExpiryFefoAndSettingsAreProspective()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        await s.Settings.SaveAsync(5, 100, 90, 300); await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key());
        s.Clock.Now = s.Clock.Now.AddDays(30); await s.Operations.EarnBonusesAsync(id, 6000, TestStore.Key());
        await s.Settings.SaveAsync(3, 30, 30, 300);
        await s.Operations.RedeemBonusesAsync(id, 400, 10000, TestStore.Key());
        await using (var db = s.CreateDbContext()) { var lots = await db.BonusLots.OrderBy(x => x.Id).ToListAsync(); Assert.Equal(100, lots[0].Remaining); Assert.Equal(300, lots[1].Remaining); Assert.Equal(new DateTime(2027,1,29,19,0,0,DateTimeKind.Utc), lots[0].ExpiresAtUtc); }
        s.Clock.Now = new DateTimeOffset(2027, 1, 29, 19, 0, 0, TimeSpan.Zero);
        // Новый экземпляр сервиса имитирует перезапуск, никакого таймера.
        var restarted = new LoyaltyOperationService(s, s.Gate, s.Access, s.Clock); await restarted.ProcessExpirationsAsync(); await restarted.ProcessExpirationsAsync();
        Assert.Equal(300, (await restarted.GetSummaryAsync(id)).Customer.BonusBalance);
        await using var final = s.CreateDbContext(); Assert.Single(await final.LoyaltyTransactions.Where(x => x.TransactionType == TransactionType.Expiration).ToListAsync());
        Assert.Equal(3, (await s.Settings.GetAsync()).EarnPercent); Assert.Equal(30, (await s.Settings.GetAsync()).ExpirationDays);
    }
    [Fact] public async Task MultipleLotsUnlimitedAndCancellation()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key()); // 300 unlimited
        await s.Settings.SaveAsync(5, 100, 30, 300); await s.Operations.EarnBonusesAsync(id, 1000, TestStore.Key()); // 50 expiring
        var redeem = await s.Operations.RedeemBonusesAsync(id, 100, 1000, TestStore.Key());
        await using (var db = s.CreateDbContext()) { var lots = await db.BonusLots.OrderBy(x => x.Id).ToListAsync(); Assert.Equal(250, lots[0].Remaining); Assert.Equal(0, lots[1].Remaining); }
        s.Clock.Now = s.Clock.Now.AddDays(31);
        string key = TestStore.Key(); await s.Operations.CancelTransactionAsync(redeem.Id, "Ошибочное списание", key);
        await s.Operations.CancelTransactionAsync(redeem.Id, "Ошибочное списание", key);
        Assert.Equal(300, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance); // expired 50 not revived
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Operations.CancelTransactionAsync(redeem.Id, "Повтор", TestStore.Key()));
        s.Clock.Now = s.Clock.Now.AddYears(10); await s.Operations.ProcessExpirationsAsync(); Assert.Equal(300, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public async Task CancelEarnAndCorrection()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer();
        var earned = await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key()); await s.Operations.CancelTransactionAsync(earned.Id, "Ошибка", TestStore.Key());
        await s.Operations.CorrectAsync(id, 100, TestStore.Key(), "Компенсация владельца"); await s.Operations.CorrectAsync(id, -10, TestStore.Key(), "Исправление");
        Assert.Equal(90, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance); await DatabaseMaintenance.ValidateCurrentAsync(s.PathName);
    }
    [Fact] public async Task CashierPermissionsAndDeactivation()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer(); await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key());
        await s.Access.SaveUserAsync(null, "Кассир", "Cashier-pass-123", false, true, true, false, true); await s.Access.LoginAsync("кассир", "Cashier-pass-123");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Settings.SaveAsync(10, 50, 30, 300));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Customers.SetActiveAsync(id, false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Operations.RedeemBonusesAsync(id, 1, 10, TestStore.Key()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => s.Backups.CreateBackupAsync(s.DirectoryPath));
        await s.Operations.EarnBonusesAsync(id, 100, TestStore.Key());
        await s.Access.LoginAsync("Владелец", "Test-password-123"); await s.Customers.SetActiveAsync(id, false);
        Assert.Empty(await s.Customers.SearchAsync("")); Assert.Single(await s.Customers.SearchAsync("", true));
        await using var db = s.CreateDbContext(); Assert.Equal(2, await db.LoyaltyTransactions.CountAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Operations.EarnBonusesAsync(id, 100, TestStore.Key()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => s.Access.SaveUserAsync(1, "Владелец", null, false, true, true, true, true));
    }
    [Fact] public void PasswordHashUsesSalt() { string a = AccessService.Hash("some-password-123"), b = AccessService.Hash("some-password-123"); Assert.NotEqual(a,b); Assert.True(AccessService.Verify("some-password-123", a)); Assert.False(AccessService.Verify("wrong", a)); }
    [Fact] public async Task BackupRestoreAndInvalidFile()
    {
        await using var s = new TestStore(); await s.InitializeAsync(); int id = await s.Customer(); await s.Operations.EarnBonusesAsync(id, 10000, TestStore.Key());
        string backup = await s.Backups.CreateBackupAsync(Path.Combine(s.DirectoryPath, "copies")); await DatabaseMaintenance.CheckAsync(backup);
        await s.Operations.RedeemBonusesAsync(id, 100, 1000, TestStore.Key()); string emergency = await s.Backups.RestoreAsync(backup, s.PathName); Assert.True(File.Exists(emergency));
        await s.Access.LoginAsync("Владелец", "Test-password-123"); Assert.Equal(300, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        string bad = Path.Combine(s.DirectoryPath, "bad.db"); await File.WriteAllTextAsync(bad, "not a database");
        await Assert.ThrowsAnyAsync<Exception>(() => s.Backups.RestoreAsync(bad, s.PathName)); Assert.Equal(300, (await s.Operations.GetSummaryAsync(id)).Customer.BonusBalance);
        await DatabaseMaintenance.AutomaticBackupAsync(s.PathName); await DatabaseMaintenance.AutomaticBackupAsync(s.PathName);
        Assert.Single(Directory.GetFiles(Path.Combine(s.DirectoryPath, "Backups"), "loyalty_auto_*.db"));
    }
    [Fact] public async Task LegacyMigrationPreservesCustomersHistoryAndBalance()
    {
        await using var s = new TestStore();
        await using (var db = s.CreateDbContext()) {
            await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First());
            await db.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory; DROP TABLE IF EXISTS __EFMigrationsLock;");
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Customers (Name,PhoneNumber,RegistrationDate,BonusBalance,IsActive,Note) VALUES ('Старый клиент','7051234567',638000000000000000,500,1,'Сохранить'); INSERT INTO LoyaltyTransactions (CustomerId,Timestamp,TransactionType,Amount,PurchaseAmount,BalanceAfter,Comment,RelatedTransactionId) VALUES (1,638000000000000000,1,500,1000000,500,'Старая операция',NULL);");
        }
        await DatabaseMaintenance.InitializeAsync(s.PathName); await DatabaseMaintenance.InitializeAsync(s.PathName);
        await using var migrated = s.CreateDbContext(); Assert.Equal(500, (await migrated.Customers.SingleAsync()).BonusBalance);
        var lot = await migrated.BonusLots.SingleAsync(); Assert.Null(lot.ExpiresAtUtc); Assert.Equal(500,lot.Remaining); Assert.True(lot.IsLegacy);
        Assert.Equal("Старая операция", (await migrated.LoyaltyTransactions.SingleAsync()).Comment);
        Assert.Single(Directory.GetFiles(Path.Combine(s.DirectoryPath,"Backups"),"loyalty_before_upgrade_*.db"));
        await Assert.ThrowsAsync<SqliteException>(() => migrated.Database.ExecuteSqlRawAsync("DELETE FROM LoyaltyTransactions"));
    }
    [Fact] public async Task UnknownSchemaDoesNotReplaceOriginal()
    {
        await using var s = new TestStore(); await using (var db = s.CreateDbContext()) { await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First()); await db.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory; DROP TABLE IF EXISTS __EFMigrationsLock; ALTER TABLE Customers ADD COLUMN Unknown TEXT;"); }
        byte[] before = await File.ReadAllBytesAsync(s.PathName); await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseMaintenance.InitializeAsync(s.PathName)); Assert.Equal(before, await File.ReadAllBytesAsync(s.PathName));
    }
}
