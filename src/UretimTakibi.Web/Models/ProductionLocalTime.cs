using System.Globalization;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Models;

public static class ProductionLocalTime
{
    public static DateTimeOffset ToUtc(DateTime local)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), ShiftSchedulingService.TimeZone);

    public static string Display(DateTimeOffset time)
        => TimeZoneInfo.ConvertTime(time, ShiftSchedulingService.TimeZone).ToString("dd.MM.yyyy HH:mm:ss");

    public static DateOnly Date(DateTimeOffset time)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, ShiftSchedulingService.TimeZone).DateTime);

    public static string Input(DateTimeOffset time)
        => TimeZoneInfo.ConvertTime(time, ShiftSchedulingService.TimeZone).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
}
