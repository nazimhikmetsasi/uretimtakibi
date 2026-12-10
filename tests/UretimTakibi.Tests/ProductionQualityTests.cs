using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    private const string QualityActor = "quality";

    [Fact]
    public async Task DirectBlockStopsOnlyTheSelectedPartLot()
    {
        var lot = await SelectFirst();
        var original = await Report(lot.Id, 98, 2);
        var command = new BlockPartLot(_repo.Order.Id, lot.Id, "Ölçü kontrolü", QualityActor);
        var blocked = await _service.BlockPartLotAsync(command, Token);
        var replay = await _service.BlockPartLotAsync(command, Token);

        Assert.Equal(blocked.DirectBlock, replay.DirectBlock);
        Assert.Equal("Ölçü kontrolü", blocked.DirectBlock!.Reason);
        Assert.Equal(QualityActor, blocked.DirectBlock.BlockedBy);
        Assert.Null(_repo.First.BlockedAt);
        var denied = await Assert.ThrowsAsync<ProductionRuleException>(() => Report(lot.Id, 1, 0));
        Assert.Equal(ProductionError.BlockedPartLot, denied.Error);

        var next = await _service.SelectMaterialAsync(new(_repo.Order.Id, _repo.First.Id, lot.Id, Guid.NewGuid(), "operator"), Token);
        Assert.NotEqual(lot.Id, next.Id);
        Assert.Equal("SAC-012", next.MaterialCode);
        Assert.Equal(10, (await Report(next.Id, 10, 0)).Good);
        var trace = Assert.IsType<TraceDetails>(await _service.TraceAsync(lot.Code, Token));
        Assert.Equal(original.Id, Assert.Single(trace.Lot.Reports).Id);
    }

    [Fact]
    public async Task ConfirmedScrapReclassifiesPiecesAndSurvivesAProductionCorrection()
    {
        var lot = await SelectFirst();
        var original = await Report(lot.Id, 98, 2);
        await _service.BlockPartLotAsync(new(_repo.Order.Id, lot.Id, "Parça kontrolü", QualityActor), Token);
        var command = new ConfirmQualityScrap(_repo.Order.Id, original.Id, 0, Guid.NewGuid(), 3, "Çapak", QualityActor);

        var final = await _service.ConfirmQualityScrapAsync(command, Token);
        var replay = await _service.ConfirmQualityScrapAsync(command, Token);
        Assert.Equal(original.ProducedAt, final.ProducedAt);
        Assert.Equal((95, 5, 98, 2), (final.Good, final.Scrap, final.ReportedGood, final.ReportedScrap));
        Assert.Equal(3, Assert.Single(replay.Revisions).AdditionalQualityScrap);
        Assert.Equal(1, replay.Version);

        var updated = await _service.CorrectAsync(new(_repo.Order.Id, original.Id, 1, Guid.NewGuid(), 97, 3,
            "Operatör sayım düzeltmesi", Operator), Token);
        Assert.Equal((94, 6, 3), (updated.Good, updated.Scrap, updated.QualityScrap));
        Assert.Equal(98, _repo.Order.PartLots[0].Reports[0].GoodQuantity);
        Assert.Equal(94, (await _service.GetAsync(_repo.Order.Id, Token))!.Good);
    }

    [Fact]
    public async Task ScrapRequiresQuarantineAndCannotExceedRemainingGoodPieces()
    {
        var lot = await SelectFirst();
        var report = await Report(lot.Id, 10, 0);
        var command = new ConfirmQualityScrap(_repo.Order.Id, report.Id, 0, Guid.NewGuid(), 3, "Ölçü dışı", QualityActor);
        var denied = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.ConfirmQualityScrapAsync(command, Token));
        Assert.Equal(ProductionError.Conflict, denied.Error);

        await _service.BlockPartLotAsync(new(_repo.Order.Id, lot.Id, "Parça kontrolü", QualityActor), Token);
        await _service.ConfirmQualityScrapAsync(command, Token);
        var stale = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.ConfirmQualityScrapAsync(command with { RequestId = Guid.NewGuid() }, Token));
        Assert.Equal(ProductionError.Conflict, stale.Error);
        var tooMany = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.ConfirmQualityScrapAsync(command with { RequestId = Guid.NewGuid(), ExpectedVersion = 1, Quantity = 8 }, Token));
        Assert.Equal(ProductionError.InvalidQuantity, tooMany.Error);

        var badCorrection = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CorrectAsync(
            new(_repo.Order.Id, report.Id, 1, Guid.NewGuid(), 2, 1, "Eksik sayım", Operator), Token));
        Assert.Equal(ProductionError.InvalidQuantity, badCorrection.Error);
        Assert.Single(_repo.Order.PartLots[0].Reports[0].Revisions);
    }
}
