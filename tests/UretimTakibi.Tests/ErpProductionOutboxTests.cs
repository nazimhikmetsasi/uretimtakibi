using UretimTakibi.Application;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    [Fact]
    public async Task Erp_order_queues_full_quantities_once_for_initial_late_and_revised_reports()
    {
        var store = new MemoryRepository("SAT-1001");
        var service = new ProductionService(store, TimeProvider.System);
        var orderId = store.Order.Id;
        var lot = await service.SelectMaterialAsync(new(orderId, store.First.Id, null, Guid.NewGuid(), Operator.Id), Token);
        var normal = new RecordProduction(orderId, lot.Id, Guid.NewGuid(), 98, 2, Operator.Id);
        var original = await service.RecordAsync(normal, Token);
        await service.RecordAsync(normal, Token);
        var missing = new RecordMissingProduction(orderId, lot.Id, Guid.NewGuid(), 10, 0,
            original.ProducedAt, "Eksik kasa", Operator);
        var backfill = await service.RecordMissingAsync(missing, Token);
        await service.RecordMissingAsync(missing, Token);

        var correction = new CorrectProduction(orderId, original.Id, 0, Guid.NewGuid(), 100, 3, "Sayım", Operator);
        var corrected = await service.CorrectAsync(correction, Token);
        await service.CorrectAsync(correction, Token);
        await service.BlockPartLotAsync(new(orderId, lot.Id, "Çapak", "kalite"), Token);
        var scrap = new ConfirmQualityScrap(orderId, original.Id, 1, Guid.NewGuid(), 3, "Kesin ıskarta", "kalite");
        var final = await service.ConfirmQualityScrapAsync(scrap, Token);
        await service.ConfirmQualityScrapAsync(scrap, Token);
        await service.RecordAsync(normal, Token);

        var reports = Assert.Single(store.Order.PartLots).Reports;
        var snapshots = reports.Single(item => item.Id == original.Id).ErpMessages.OrderBy(item => item.Version).ToArray();
        Assert.Equal([(0, 98, 2), (1, 100, 3), (2, 97, 6)],
            snapshots.Select(item => (item.Version, item.GoodQuantity, item.ScrapQuantity)));
        Assert.All(snapshots, item =>
        {
            Assert.Equal(original.Id, item.ReportId);
            Assert.Equal("SAT-1001", item.ExternalOrderNumber);
            Assert.Equal(lot.Code, item.PartLotCode);
            Assert.Equal(lot.MaterialCode, item.MaterialLotCode);
            Assert.Equal(original.ShiftCode, item.ShiftCode);
            Assert.Equal(original.ProducedAt, item.ProducedAt);
            Assert.Null(item.SentAt);
        });
        var late = Assert.Single(reports.Single(item => item.Id == backfill.Id).ErpMessages);
        Assert.Equal((backfill.Id, 0, 10, 0), (late.ReportId, late.Version, late.GoodQuantity, late.ScrapQuantity));
        Assert.Equal(1, corrected.ErpDelivery?.Version);
        Assert.Equal(2, final.ErpDelivery?.Version);
    }

    [Fact]
    public async Task Local_order_does_not_queue_an_erp_message()
    {
        var lot = await SelectFirst();
        var report = await Report(lot.Id, 20, 1);

        Assert.Empty(Assert.Single(_repo.Order.PartLots[0].Reports).ErpMessages);
        Assert.Null(report.ErpDelivery);
    }
}
