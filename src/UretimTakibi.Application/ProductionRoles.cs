namespace UretimTakibi.Application;

public static class ProductionRoles
{
    public const string Operator = "Operator";
    public const string Quality = "Quality";
    public const string Supervisor = "Supervisor";
    public const string ProductionEditors = Operator + "," + Supervisor;
    public const string TraceReaders = Quality + "," + Supervisor;

    public const string SatinAlma = "SatinAlma";
    public const string Satis = "Satis";
    public const string Muhasebe = "Muhasebe";
    public const string UretimPlanlama = "UretimPlanlama";
    public const string Yonetici = "Yonetici";

    public const string ErpOkuma = SatinAlma + "," + Satis + "," + Muhasebe + "," + UretimPlanlama + "," + Yonetici + "," + Supervisor;
    public const string FinansYetki = Muhasebe + "," + Yonetici;
    public const string SatisYetki = Satis + "," + Yonetici;
    public const string SatinAlmaYetki = SatinAlma + "," + Yonetici;
    public const string UretimPlanlamaYetki = UretimPlanlama + "," + Yonetici + "," + Supervisor;
    public const string DashboardYetki = Yonetici + "," + Supervisor;

    // Eski İngilizce isimler geriye uyumluluk için
    public const string Purchasing = SatinAlma;
    public const string Sales = Satis;
    public const string Accounting = Muhasebe;
}
