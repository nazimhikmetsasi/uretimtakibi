namespace UretimTakibi.Web.Models;

public static class ProductionLocalTime
{
    private static readonly TimeZoneInfo Turkey = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public static DateTimeOffset ToUtc(DateTime local)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Turkey);

    public static string Display(DateTimeOffset time)
        => TimeZoneInfo.ConvertTime(time, Turkey).ToString("dd.MM.yyyy HH:mm:ss");
}
