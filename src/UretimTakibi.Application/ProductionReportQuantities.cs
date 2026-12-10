using UretimTakibi.Domain;

namespace UretimTakibi.Application;

internal readonly record struct ProductionReportQuantities(int ReportedGood, int ReportedScrap, int QualityScrap)
{
    public int Good => ReportedGood - QualityScrap;
    public int Scrap => ReportedScrap + QualityScrap;

    public static ProductionReportQuantities From(ProductionReport report)
    {
        var latest = report.Revisions.Where(item => item.AdditionalQualityScrap == 0).MaxBy(item => item.Version);
        return new(latest?.Good ?? report.GoodQuantity, latest?.Scrap ?? report.ScrapQuantity,
            report.Revisions.Sum(item => item.AdditionalQualityScrap));
    }
}
