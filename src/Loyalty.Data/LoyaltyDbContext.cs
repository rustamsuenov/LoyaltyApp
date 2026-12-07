using Loyalty.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Loyalty.Data;

public sealed class LoyaltyDbContext(DbContextOptions<LoyaltyDbContext> options)
    : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();
    public DbSet<Settings> Settings => Set<Settings>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<MarketingSettings> MarketingSettings => Set<MarketingSettings>();
    public DbSet<GiftClaim> GiftClaims => Set<GiftClaim>();
    public DbSet<StoreProfile> StoreProfiles => Set<StoreProfile>();
    public DbSet<BonusLot> BonusLots => Set<BonusLot>();
    public DbSet<BonusAllocation> BonusAllocations => Set<BonusAllocation>();
    public DbSet<Employee> Users => Set<Employee>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<SettingsChange> SettingsChanges => Set<SettingsChange>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LoyaltyDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnlyHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAppendOnlyHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureAppendOnlyHistory()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries().Any(entry => (entry.Entity is LoyaltyTransaction or BonusAllocation or AuditEntry or SettingsChange or GiftClaim) && entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException(
                "Историю нельзя редактировать или удалять. Создайте компенсирующую операцию.");
        }
    }
}
