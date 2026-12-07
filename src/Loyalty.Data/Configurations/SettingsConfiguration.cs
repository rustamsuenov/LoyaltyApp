using Loyalty.Core.Models;
using Loyalty.Data.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Loyalty.Data.Configurations;

internal sealed class SettingsConfiguration : IEntityTypeConfiguration<Settings>
{
    public void Configure(EntityTypeBuilder<Settings> b)
    {
        b.ToTable("Settings", t =>
        {
            t.HasCheckConstraint("CK_Settings_SingleRow", "Id = 1");
            t.HasCheckConstraint("CK_Settings_EarnPercent",
                "typeof(EarnPercent) = 'integer' AND EarnPercent BETWEEN 0 AND 10000");
            t.HasCheckConstraint("CK_Settings_BackupDirectory",
                "length(trim(BackupDirectory)) BETWEEN 1 AND 1024");
        });

        b.Property(x => x.MaxRedeemPercent).HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.ToTable("Settings", t => {
            t.HasCheckConstraint("CK_Settings_Redeem", "MaxRedeemPercent BETWEEN 0 AND 10000");
            t.HasCheckConstraint("CK_Settings_Expiry", "ExpirationDays IS NULL OR ExpirationDays BETWEEN 1 AND 36500");
            t.HasCheckConstraint("CK_Settings_Zone", "UtcOffsetMinutes BETWEEN -720 AND 840 AND UtcOffsetMinutes % 15 = 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.EarnPercent)
            .HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.Property(x => x.BackupDirectory).HasMaxLength(1024).IsRequired();
        b.Property(x => x.LastSuccessfulAutomaticBackupUtc)
            .HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.HasData(new Settings());
    }
}
