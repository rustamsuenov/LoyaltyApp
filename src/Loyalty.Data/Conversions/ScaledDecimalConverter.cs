using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Loyalty.Data.Conversions;

// Масштаб 1: целые баллы; масштаб 100: сотые доли суммы или процента.
internal sealed class ScaledDecimalConverter(decimal scale)
    : ValueConverter<decimal, long>(
        value => Encode(value, scale),
        value => value / scale)
{
    private static long Encode(decimal value, decimal scale)
    {
        if (scale <= 0m)
            throw new ArgumentOutOfRangeException(nameof(scale));

        decimal scaled = value * scale;
        if (scaled != decimal.Truncate(scaled))
            throw new InvalidOperationException(
                "Значение содержит недопустимые дробные разряды.");

        // Переполнение — ошибка; тихое усечение/округление запрещено.
        return checked((long)scaled);
    }
}
