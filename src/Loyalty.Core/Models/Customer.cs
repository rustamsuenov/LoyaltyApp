namespace Loyalty.Core.Models;

public sealed class Customer
{
    public int Id { get; private set; }
    public required string Name { get; set; }
    public required string PhoneNumber { get; set; }
    public DateTime RegistrationDate { get; init; } = DateTime.UtcNow;

    // UI может читать баланс; изменять его будет только сборка Services.
    public decimal BonusBalance { get; internal set; }
    public bool IsActive { get; set; } = true;
    public string? Note { get; set; }
    public int? BirthDay { get; set; }
    public int? BirthMonth { get; set; }
    public int? BirthYear { get; set; }

    public ICollection<LoyaltyTransaction> Transactions { get; } =
        new List<LoyaltyTransaction>();
}
