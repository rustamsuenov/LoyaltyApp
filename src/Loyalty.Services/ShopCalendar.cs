namespace Loyalty.Services;

public static class ShopCalendar
{
    // Казахстан: единое UTC+05:00. Фиксированный часовой пояс не зависит от обновлений Windows.
    // Срок N календарных дней: день начисления — первый; сгорание в 00:00 после последнего дня.
    public static DateTime? Expiration(DateTime utc, int? days, int offsetMinutes)
    {
        if (days is null) return null;
        if (days < 1 || days > 36500) throw new ArgumentException("Срок: от 1 до 36500 дней.");
        return DateTime.SpecifyKind(utc.AddMinutes(offsetMinutes).Date.AddDays(days.Value).AddMinutes(-offsetMinutes), DateTimeKind.Utc);
    }
    public static DateTime Local(DateTime utc, int offsetMinutes) => DateTime.SpecifyKind(utc.AddMinutes(offsetMinutes), DateTimeKind.Unspecified);
}
