using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Loyalty.Services;
namespace Loyalty.Wpf.ViewModels;

public partial class BonusDialogViewModel : ObservableObject
{
    private readonly bool redeem;
    private readonly decimal balance, rate, cap;
    [ObservableProperty] private string purchaseText = "";
    [ObservableProperty] private string pointsText = "";
    public string CustomerText { get; }
    public string Unit { get; }
    public string Heading => redeem ? "Списание бонусов" : "Начисление бонусов";
    public bool IsRedeem => redeem;
    public string PromotionDescription { get; }
    public string Rules => redeem ? $"Баланс: {balance:N0} • Лимит: {cap:0.##}% покупки • 1 бонус = 1 ₸" : $"{PromotionDescription} • Округление до целого бонуса";
    public string Preview {
        get {
            if (!TryNumber(PurchaseText, out var amount)) return "Введите сумму покупки в тенге";
            try { return redeem ? $"Можно списать до {LoyaltyCalculationService.RedemptionLimit(amount, cap, balance):N0} {Unit}" : $"Будет начислено {LoyaltyCalculationService.CalculateEarnAtEffectiveRate(amount, rate):N0} {Unit}"; }
            catch (ArgumentException e) { return e.Message; }
        }
    }
    public BonusDialogViewModel(bool redeem, CustomerSummary summary) { this.redeem = redeem; Unit = summary.BonusUnit; CustomerText = $"{summary.Customer.Name} · {summary.Customer.PhoneNumber}"; balance = summary.Customer.BonusBalance; rate = summary.Offer?.EffectivePercent ?? summary.Settings.EarnPercent; PromotionDescription = summary.Offer?.Description ?? $"Начисление {rate}%"; cap = summary.Settings.MaxRedeemPercent; }
    partial void OnPurchaseTextChanged(string value) => OnPropertyChanged(nameof(Preview));
    public (decimal Purchase, decimal Points) Validate()
    {
        if (!TryNumber(PurchaseText, out var purchase)) throw new ArgumentException("Введите сумму покупки."); LoyaltyCalculationService.ValidatePurchase(purchase);
        decimal points = 0;
        if (redeem && (!TryNumber(PointsText, out points) || points <= 0 || decimal.Truncate(points) != points || points > LoyaltyCalculationService.RedemptionLimit(purchase, cap, balance)))
            throw new ArgumentException("Введите целое количество бонусов в пределах доступного лимита.");
        return (purchase, points);
    }
    public static bool TryNumber(string text, out decimal value) => decimal.TryParse(text.Replace(" ", "").Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
