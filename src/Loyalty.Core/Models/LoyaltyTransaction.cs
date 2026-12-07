using Loyalty.Core.Enums;

namespace Loyalty.Core.Models;

public sealed class LoyaltyTransaction
{
    public long Id { get; private set; }
    public string? OperationId { get; init; }
    public string? RequestHash { get; init; }
    public string? Actor { get; init; }
    public decimal? EarnPercentSnapshot { get; init; }
    public int? EmployeeId { get; init; }
    public int? CampaignId { get; init; }
    public string? CampaignName { get; init; }
    public decimal? CampaignMultiplier { get; init; }
    public string? CampaignSnapshot { get; init; }
    public string? GiftRulesSnapshot { get; init; }
    public int? GiftOccasionYear { get; init; }
    public int CustomerId { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    public TransactionType TransactionType { get; init; }

    // Изменение баланса СО ЗНАКОМ: начисление +, списание -.
    public decimal Amount { get; init; }
    public decimal? PurchaseAmount { get; init; }
    public decimal BalanceAfter { get; init; }
    public string? Comment { get; init; }
    public long? RelatedTransactionId { get; init; }

    public Customer Customer { get; init; } = null!;
    public LoyaltyTransaction? RelatedTransaction { get; init; }
}
