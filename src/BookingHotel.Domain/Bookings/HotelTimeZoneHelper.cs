using System;

namespace BookingHotel.Bookings;

public static class HotelTimeZoneHelper
{
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";
    private static readonly TimeZoneInfo VietnamFallbackTimeZone =
        TimeZoneInfo.CreateCustomTimeZone("Asia/Ho_Chi_Minh", TimeSpan.FromHours(7), "(UTC+07:00) Ho Chi Minh", "Indochina Time");

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        var candidate = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId.Trim();
        if (TryFindTimeZone(candidate, out var tz))
        {
            return tz;
        }

        if (string.Equals(candidate, "Asia/Ho_Chi_Minh", StringComparison.OrdinalIgnoreCase) &&
            TryFindTimeZone("SE Asia Standard Time", out var winVn))
        {
            return winVn;
        }

        if (TryFindTimeZone(DefaultTimeZoneId, out var defaultTz))
        {
            return defaultTz;
        }

        if (TryFindTimeZone("SE Asia Standard Time", out var fallbackWin))
        {
            return fallbackWin;
        }

        return VietnamFallbackTimeZone;
    }

    public static DateTime GetHotelNow(DateTime utcOrLocalNow, string? timeZoneId)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var utc = utcOrLocalNow.Kind switch
        {
            DateTimeKind.Utc => utcOrLocalNow,
            DateTimeKind.Local => utcOrLocalNow.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utcOrLocalNow, DateTimeKind.Utc)
        };

        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
    }

    public static DateTime GetHotelDate(DateTime utcOrLocalNow, string? timeZoneId)
    {
        return GetHotelNow(utcOrLocalNow, timeZoneId).Date;
    }

    private static bool TryFindTimeZone(string id, out TimeZoneInfo timeZone)
    {
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = VietnamFallbackTimeZone;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = VietnamFallbackTimeZone;
            return false;
        }
    }
}
