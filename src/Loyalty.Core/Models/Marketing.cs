namespace Loyalty.Core.Models;

public sealed class Campaign
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int UtcOffsetMinutes { get; set; }
    public decimal Multiplier { get; set; } = 2m;
    public bool IsEnabled { get; set; } = true;
}
public sealed class MarketingSettings
{
    public int Id { get; set; } = 1;
    public bool WelcomeEnabled { get; set; }
    public decimal WelcomeAmount { get; set; } = 200m;
    public int? WelcomeDays { get; set; } = 30;
    public bool BirthdayEnabled { get; set; }
    public decimal BirthdayAmount { get; set; } = 500m;
    public int? BirthdayDays { get; set; } = 14;
    public DateTime? BirthdayEnabledSinceUtc { get; set; }
}
public sealed class GiftClaim
{
    public long Id { get; set; }
    public int CustomerId { get; set; }
    public int Kind { get; set; }
    public int OccasionYear { get; set; }
    public long TransactionId { get; set; }
    public LoyaltyTransaction Transaction { get; set; } = null!;
}
public sealed class StoreProfile
{
    public int Id { get; set; } = 1;
    public string StoreName { get; set; } = "Мой магазин";
    public string BonusUnit { get; set; } = "бонусов";
    public string AccentKey { get; set; } = "forest";
    public byte[]? Logo { get; set; }
}
