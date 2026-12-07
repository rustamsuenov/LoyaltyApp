using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Loyalty.Data.Conversions;

internal sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, long>(
        value => Encode(value),
        value => new DateTime(value, DateTimeKind.Utc))
{
    private static long Encode(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new InvalidOperationException("Дата должна быть задана в UTC.");

        return value.Ticks;
    }
}
