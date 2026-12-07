using Loyalty.Core.Models;
using Loyalty.Data.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Loyalty.Data.Configurations;
internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> b)
    {
        b.Property(x=>x.Multiplier).HasConversion(new ScaledDecimalConverter(100m)).HasColumnType("INTEGER");
        b.Property(x=>x.StartsAtUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.Property(x=>x.EndsAtUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.ToTable("Campaigns",t=> { t.HasCheckConstraint("CK_Campaign_Dates","StartsAtUtc < EndsAtUtc"); t.HasCheckConstraint("CK_Campaign_Multiplier","Multiplier BETWEEN 100 AND 1000"); });
    }
}
internal sealed class MarketingSettingsConfiguration : IEntityTypeConfiguration<MarketingSettings>
{
    public void Configure(EntityTypeBuilder<MarketingSettings> b)
    {
        b.Property(x=>x.Id).ValueGeneratedNever();
        b.Property(x=>x.WelcomeAmount).HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        b.Property(x=>x.BirthdayAmount).HasConversion(new ScaledDecimalConverter(1m)).HasColumnType("INTEGER");
        b.Property(x=>x.BirthdayEnabledSinceUtc).HasConversion(new UtcDateTimeConverter()).HasColumnType("INTEGER");
        b.ToTable("MarketingSettings",t=> { t.HasCheckConstraint("CK_Marketing_Single","Id=1"); t.HasCheckConstraint("CK_Gift_Amounts","WelcomeAmount BETWEEN 1 AND 1000000 AND BirthdayAmount BETWEEN 1 AND 1000000"); t.HasCheckConstraint("CK_Gift_Days","(WelcomeDays IS NULL OR WelcomeDays BETWEEN 1 AND 36500) AND (BirthdayDays IS NULL OR BirthdayDays BETWEEN 1 AND 36500)"); });
        b.HasData(new MarketingSettings());
    }
}
internal sealed class GiftClaimConfiguration : IEntityTypeConfiguration<GiftClaim>
{
    public void Configure(EntityTypeBuilder<GiftClaim> b)
    {
        b.HasIndex(x=>new { x.CustomerId,x.Kind,x.OccasionYear }).IsUnique();
        b.HasOne<Customer>().WithMany().HasForeignKey(x=>x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x=>x.Transaction).WithMany().HasForeignKey(x=>x.TransactionId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("GiftClaims",t=>t.HasCheckConstraint("CK_GiftClaim_Kind","(Kind=6 AND OccasionYear=0) OR (Kind=7 AND OccasionYear BETWEEN 1900 AND 9999)"));
    }
}
internal sealed class StoreProfileConfiguration : IEntityTypeConfiguration<StoreProfile>
{
    public void Configure(EntityTypeBuilder<StoreProfile> b)
    {
        b.Property(x=>x.Id).ValueGeneratedNever(); b.HasData(new StoreProfile());
        b.ToTable("StoreProfiles",t=> { t.HasCheckConstraint("CK_Profile_Single","Id=1"); t.HasCheckConstraint("CK_Profile_Text","length(trim(StoreName)) BETWEEN 1 AND 100 AND length(trim(BonusUnit)) BETWEEN 1 AND 30"); });
    }
}
