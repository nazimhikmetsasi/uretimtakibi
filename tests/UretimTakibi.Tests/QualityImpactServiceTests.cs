using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class QualityImpactServiceTests
{
    [Fact]
    public async Task ReportCountsOnlyExplicitLotLinks()
    {
        var material = new MaterialLot { Id = Guid.NewGuid(), Code = "SAC-012", BlockedAt = DateTimeOffset.UtcNow };
        var lot = new PartLot { Id = Guid.NewGuid(), Code = "PL-01", MaterialLot = material, OpenedBy = "operator" };
        lot.Reports.Add(new ProductionReport { GoodQuantity = 20, ScrapQuantity = 5, RecordedBy = "operator" });
        var order = new WorkOrder
        {
            Id = Guid.NewGuid(),
            Number = "UE-01",
            Product = new Product { Code = "P-01", Name = "Pres parçası" },
            Inventory = new WorkOrderInventory
            {
                PostedAt = DateTimeOffset.UtcNow,
                Warehouse = new Warehouse { Code = "DP-01", Name = "Üretim deposu" }
            }
        };
        order.PartLots.Add(lot);
        var repo = new ImpactRepository(new(material, [order],
            [Shipment(lot.Id, ShipmentStatus.Shipped, 4), Shipment(lot.Id, ShipmentStatus.Planned, 5),
             Shipment(null, ShipmentStatus.Shipped, 11)]));

        var report = Assert.IsType<QualityImpactReport>(
            await new QualityImpactService(repo).GetAsync(material.Id, TestContext.Current.CancellationToken));
        var item = Assert.Single(report.Lots);
        Assert.Equal("Üretim deposu", item.ProductionWarehouse);
        Assert.True(item.IsHeld);
        Assert.Equal(20, item.Good);
        Assert.Equal(5, item.Scrap);
        Assert.Equal(4m, item.Shipped);
        Assert.Equal(5m, item.Planned);
        Assert.Equal(11m, Assert.Single(report.Shipments, shipment => shipment.PartLotId is null).Quantity);
    }

    private static QualityImpactShipment Shipment(Guid? lotId, ShipmentStatus status, decimal quantity) =>
        new(Guid.NewGuid(), "SH-01", lotId, lotId.HasValue ? "PL-01" : null, "SO-01", "Örnek müşteri",
            "Depo", status, quantity, null, null);

    private sealed class ImpactRepository(QualityImpactSource source) : IQualityImpactRepository
    {
        public Task<QualityImpactSource?> FindAsync(Guid materialId, CancellationToken token) =>
            Task.FromResult<QualityImpactSource?>(source.Material.Id == materialId ? source : null);
    }
}
