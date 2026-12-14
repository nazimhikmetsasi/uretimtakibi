
using System.Security.Claims;

namespace UretimTakibi.Application;

public static class ProductionRoles
{
    public const string Operator = "Operator";
    public const string Quality = "Quality";
    public const string Supervisor = "Supervisor";
    public const string Satis = "Satış Yöneticisi";
    public const string SatinAlma = "Satın Alma";
    public const string Muhasebe = "Muhasebe";
    public const string UretimPlanlama = "Üretim Planlama";
    public const string Yonetici = "Yönetici";

    public const string ProductionEditors = Operator + "," + Supervisor;
    public const string TraceReaders = Quality + "," + Supervisor;
    public const string SalesUsers = Satis + "," + Supervisor + "," + Yonetici;
    public const string SalesApprovers = Supervisor + "," + Yonetici;
    public const string PurchasingUsers = SatinAlma + "," + Yonetici;
    public const string FinanceUsers = Muhasebe + "," + Yonetici;
    public const string MaterialPlanners = UretimPlanlama + "," + Supervisor + "," + Yonetici;
    public const string CompanyUsers = Satis + "," + SatinAlma + "," + Yonetici;
    public const string ProductUsers = CompanyUsers + "," + UretimPlanlama + "," + Supervisor;
    public const string StockUsers = SatinAlma + "," + UretimPlanlama + "," + Supervisor + "," + Yonetici;
    public const string StockEditors = SatinAlma + "," + Supervisor + "," + Yonetici;

    public static bool HasAnyRole(this ClaimsPrincipal user, string roles) =>
        roles.Split(',').Any(user.IsInRole);
}
