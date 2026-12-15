using UretimTakibi.Application;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ProductionRolesTests
{
    [Fact]
    public void ErpOkuma_contains_all_erp_roles()
    {
        var roles = ProductionRoles.ErpOkuma.Split(',');
        Assert.Contains(ProductionRoles.SatinAlma, roles);
        Assert.Contains(ProductionRoles.Satis, roles);
        Assert.Contains(ProductionRoles.Muhasebe, roles);
        Assert.Contains(ProductionRoles.UretimPlanlama, roles);
        Assert.Contains(ProductionRoles.Yonetici, roles);
    }

    [Fact]
    public void FinansYetki_includes_muhasebe_and_yonetici()
    {
        var roles = ProductionRoles.FinansYetki.Split(',');
        Assert.Contains(ProductionRoles.Muhasebe, roles);
        Assert.Contains(ProductionRoles.Yonetici, roles);
        Assert.DoesNotContain(ProductionRoles.Satis, roles);
    }

    [Fact]
    public void SatisYetki_includes_satis_and_yonetici()
    {
        var roles = ProductionRoles.SatisYetki.Split(',');
        Assert.Contains(ProductionRoles.Satis, roles);
        Assert.Contains(ProductionRoles.Yonetici, roles);
        Assert.DoesNotContain(ProductionRoles.Muhasebe, roles);
    }

    [Fact]
    public void SatinAlmaYetki_includes_satinalma_and_yonetici()
    {
        var roles = ProductionRoles.SatinAlmaYetki.Split(',');
        Assert.Contains(ProductionRoles.SatinAlma, roles);
        Assert.Contains(ProductionRoles.Yonetici, roles);
    }

    [Fact]
    public void DashboardYetki_includes_yonetici_and_supervisor()
    {
        var roles = ProductionRoles.DashboardYetki.Split(',');
        Assert.Contains(ProductionRoles.Yonetici, roles);
        Assert.Contains(ProductionRoles.Supervisor, roles);
    }

    [Fact]
    public void Backward_compat_aliases_match_turkish_names()
    {
        Assert.Equal(ProductionRoles.SatinAlma, ProductionRoles.Purchasing);
        Assert.Equal(ProductionRoles.Satis, ProductionRoles.Sales);
        Assert.Equal(ProductionRoles.Muhasebe, ProductionRoles.Accounting);
    }
}
