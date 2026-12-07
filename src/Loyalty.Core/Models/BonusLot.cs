namespace Loyalty.Core.Models;

public sealed class BonusLot
{
    public long Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public long? EarnTransactionId { get; set; }
    public LoyaltyTransaction? EarnTransaction { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal Remaining { get; set; }
    public DateTime EarnedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public int UtcOffsetMinutes { get; set; } = 300;
    public bool IsLegacy { get; set; }
}
public sealed class BonusAllocation
{
    public long Id { get; set; }
    public long TransactionId { get; set; }
    public LoyaltyTransaction Transaction { get; set; } = null!;
    public long LotId { get; set; }
    public BonusLot Lot { get; set; } = null!;
    public decimal Amount { get; set; }
}
