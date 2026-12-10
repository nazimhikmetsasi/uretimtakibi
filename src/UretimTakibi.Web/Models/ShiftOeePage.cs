using System.Globalization;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Models;

public sealed record ShiftOeePage(ShiftOeeReport Report)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string Percent(decimal? ratio) => ratio is { } value
        ? "%" + (value * 100m).ToString("N2", Turkish)
        : "Hesaplanamadı";

    public static string Number(long value) => value.ToString("N0", Turkish);
    public static string Minutes(decimal seconds) => (seconds / 60m).ToString("N2", Turkish);
    public static string Cycle(decimal seconds) => seconds.ToString("0.###", Turkish);

    public static string IssueText(ShiftOeeIssue issue) => issue switch
    {
        ShiftOeeIssue.MissingIdealCycle => "En az bir iş emrinin ideal çevrim süresi eksik veya geçersiz.",
        ShiftOeeIssue.ProductionOutsidePlan => "Vardiyaya bağlı en az bir bildirim güncel plan aralığının dışında. Üretim saatini ve plan geçmişini kontrol et.",
        ShiftOeeIssue.IdealTimeExceedsRun => "Bildirilen adetlerin ideal üretim süresi çalışma süresini aşıyor. Adetleri, çevrim sürelerini ve duruşları kontrol et.",
        ShiftOeeIssue.OverlappingDowntimes => "Çakışan duruş kayıtları bulundu. Kesişen süre toplam kayıpta bir kez sayıldı.",
        _ => throw new ArgumentOutOfRangeException(nameof(issue))
    };
}
