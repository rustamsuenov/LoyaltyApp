using Loyalty.Core.Models;
using Loyalty.Data.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loyalty.Data.Configurations;

internal sealed class BonusLotConfiguration : IEntityTypeConfiguration<BonusLot>
{
    public void Configure(EntityTypeBuilder<BonusLot> b)
    {
        b.ToTable("BonusLots", t => t.HasCheckConstraint("CK_Lots_Remaining", "typeof(Remaining)='integer' AND typeof(OriginalAmount)='integer' AND OriginalAmount > 0 AND Remaining BETWEEN 0 AND OriginalAmount"));
        b.Property(x => x.OriginalAmount).HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        b.Property(x => x.Remaining).HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER").IsConcurrencyToken();
        b.Property(x => x.EarnedAtUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.Property(x => x.ExpiresAtUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.EarnTransaction).WithMany().HasForeignKey(x => x.EarnTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.EarnTransactionId).IsUnique();
        b.HasIndex(x => new { x.CustomerId, x.ExpiresAtUtc });
    }
}
internal sealed class BonusAllocationConfiguration : IEntityTypeConfiguration<BonusAllocation>
{
    public void Configure(EntityTypeBuilder<BonusAllocation> b)
    {
        b.ToTable("BonusAllocations", t => t.HasCheckConstraint("CK_Allocations_Amount", "typeof(Amount)='integer' AND Amount > 0"));
        b.Property(x => x.Amount).HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        b.HasOne(x => x.Transaction).WithMany().HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Lot).WithMany().HasForeignKey(x => x.LotId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TransactionId, x.LotId }).IsUnique();
    }
}
internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> b)
    {
        b.ToTable("Users"); b.HasIndex(x => x.NormalizedLogin).IsUnique();
        b.Property(x => x.LockedUntilUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
    }
}
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b) => b.Property(x => x.Timestamp).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
}
internal sealed class SettingsChangeConfiguration : IEntityTypeConfiguration<SettingsChange>
{
    public void Configure(EntityTypeBuilder<SettingsChange> b) => b.Property(x => x.Timestamp).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
}
