namespace Loyalty.Services;

public static class LoyaltyCalculationService
{
    public static decimal CalculateEarnAmount(decimal purchaseAmount, decimal earnPercent)
    {
        ValidatePurchase(purchaseAmount);
        ValidatePercent(earnPercent);
        return CalculateEarnAtEffectiveRate(purchaseAmount, earnPercent);
    }
    // Процент правила и множитель имеют по два знака. Их произведение не округляется:
    // округляем только окончательное количество бонусов, как в версии 1.1.
    public static decimal CalculateEarnAtEffectiveRate(decimal purchaseAmount, decimal earnPercent)
    {
        ValidatePurchase(purchaseAmount);
        if (earnPercent < 0 || earnPercent > 100 || decimal.Round(earnPercent, 4) != earnPercent)
            throw new ArgumentException("Итоговая ставка акции должна быть от 0 до 100%.");
        return decimal.Round(purchaseAmount * earnPercent / 100m, 0, MidpointRounding.AwayFromZero);
    }
    public static decimal RedemptionLimit(decimal purchase, decimal percent, decimal balance)
    {
        ValidatePurchase(purchase); ValidatePercent(percent);
        return decimal.Floor(Math.Max(0, Math.Min(balance, Math.Min(purchase, purchase * percent / 100m))));
    }
    public static void ValidatePurchase(decimal value)
    {
        if (value <= 0 || value > 1_000_000_000m || decimal.Round(value, 2) != value)
            throw new ArgumentException("Сумма покупки: от 0,01 до 1 000 000 000 ₸, не более двух знаков после запятой.");
    }
    public static void ValidatePercent(decimal value)
    {
        if (value < 0 || value > 100 || decimal.Round(value, 2) != value)
            throw new ArgumentException("Процент должен быть от 0 до 100, не более двух знаков после запятой.");
    }
    public static string NormalizePhoneNumber(string phone)
    {
        string digits = new((phone ?? "").Where(c => c is >= '0' and <= '9').ToArray());
        return digits.Length == 11 && digits[0] is '7' or '8' ? digits[1..] : digits;
    }
    public static bool IsValidPhoneNumber(string phone) => phone.Length == 10 && phone.All(c => c is >= '0' and <= '9');
}
