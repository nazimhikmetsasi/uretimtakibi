using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    [Fact]
    public async Task MaterialReservationIsProtectedAndWorkOrderPostsOnlyOnce()
    {
        var (service, stock, warehouseId, componentId, supervisor) = await SetupInventoryAsync(1200m);
        var order = _repo.Order;
        var firstRequest = new SelectMaterial(order.Id, _repo.First.Id, null, Guid.NewGuid(), "operator");
        var lot = await service.SelectMaterialAsync(firstRequest, Token);
        Assert.Equal(lot.Id, (await service.SelectMaterialAsync(firstRequest, Token)).Id);

        var before = Assert.Single(await stock.GetBalancesAsync(warehouseId, componentId, token: Token));
        Assert.Equal(1200m, before.Quantity);
        Assert.Equal(1000m, before.ReservedQuantity);
        Assert.Equal(200m, before.AvailableQuantity);
        await Assert.ThrowsAsync<ProductionRuleException>(() => stock.CreateMovementAsync(new(warehouseId, componentId,
            StockMovementType.SaleOut, 201m, 0, null, null, null, null), "seller", Token));

        var report = await service.RecordAsync(new(order.Id, lot.Id, Guid.NewGuid(), 10, 2, "operator"), Token);
        var close = new CloseWorkOrder(order.Id, order.ActivityVersion, supervisor) { LaborCost = 24m };
        await service.CloseAsync(close, Token);
        await service.CloseAsync(close, Token);

        var inventory = Assert.IsType<WorkOrderInventory>(order.Inventory);
        Assert.Equal(10, inventory.PostedGood);
        Assert.Equal(12, inventory.PostedProcessed);
        Assert.Equal(96m, inventory.MaterialCost);
        Assert.Equal(12m, inventory.FinishedUnitCost);
        var posted = Assert.Single(await stock.GetBalancesAsync(warehouseId, componentId, token: Token));
        Assert.Equal(1176m, posted.Quantity);
        Assert.Equal(0m, posted.ReservedQuantity);
        Assert.Single(await stock.ListMovementsAsync(token: Token), item => item.Type == StockMovementType.ProductionIn);

        await service.CorrectAsync(new(order.Id, report.Id, report.Version, Guid.NewGuid(), 8, 2,
            "Sentetik kasa sayımı", supervisor), Token);
        Assert.Equal(10, inventory.PostedGood);
        var correction = new ReconcileWorkOrderInventory(order.Id, order.ActivityVersion, supervisor);
        await service.ReconcileInventoryAsync(correction, Token);
        await service.ReconcileInventoryAsync(correction with { ExpectedActivityVersion = order.ActivityVersion }, Token);
        Assert.Equal(8, inventory.PostedGood);
        Assert.Equal(80m, inventory.MaterialCost);
        Assert.Equal(13m, inventory.FinishedUnitCost);
        Assert.Equal(1180m, Assert.Single(await stock.GetBalancesAsync(warehouseId, componentId, token: Token)).Quantity);
        var movements = await stock.ListMovementsAsync(token: Token);
        Assert.Single(movements, item => item.Type == StockMovementType.ProductionReturn);
        Assert.Single(movements, item => item.Type == StockMovementType.ProductionCorrectionOut);
    }

    [Fact]
    public async Task InsufficientMaterialLeavesOrderUnstarted()
    {
        var (service, stock, warehouseId, componentId, _) = await SetupInventoryAsync(999m);
        var order = _repo.Order;
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.SelectMaterialAsync(new(order.Id, _repo.First.Id, null, Guid.NewGuid(), "operator"), Token));
        Assert.Null(order.StartedAt);
        Assert.Empty(order.PartLots);
        Assert.Equal(0m, Assert.Single(await stock.GetBalancesAsync(warehouseId, componentId, token: Token)).ReservedQuantity);
    }

    [Fact]
    public async Task QuarantinedOutputDoesNotEnterFinishedStock()
    {
        var (service, stock, _, _, supervisor) = await SetupInventoryAsync(1200m);
        var order = _repo.Order;
        var lot = await service.SelectMaterialAsync(new(order.Id, _repo.First.Id, null, Guid.NewGuid(), "operator"), Token);
        await service.RecordAsync(new(order.Id, lot.Id, Guid.NewGuid(), 10, 1, "operator"), Token);
        await service.BlockPartLotAsync(new(order.Id, lot.Id, "Kalite incelemesi", "quality"), Token);
        await service.CloseAsync(new(order.Id, order.ActivityVersion, supervisor) { LaborCost = 10m }, Token);

        var details = Assert.IsType<OrderDetails>(await service.GetAsync(order.Id, Token, supervisor));
        Assert.Equal(10, details.Inventory.HeldGood);
        Assert.Equal(0, details.Inventory.PostedGood);
        Assert.Null(details.Inventory.FinishedUnitCost);
        var movements = await stock.ListMovementsAsync(token: Token);
        Assert.DoesNotContain(movements, item => item.Type == StockMovementType.ProductionIn);
        Assert.Single(movements, item => item.Type == StockMovementType.ProductionOut);
    }

    private async Task<(ProductionService Service, StockService Stock, Guid WarehouseId, Guid ComponentId, ProductionActor Supervisor)>
        SetupInventoryAsync(decimal rawStock)
    {
        var repo = new InMemoryStockRepository();
        var stock = new StockService(repo, TimeProvider.System);
        var service = new ProductionService(_repo, TimeProvider.System, stock);
        var warehouseId = repo.SeedWarehouse(Guid.NewGuid());
        var order = _repo.Order;
        repo.SeedProductWithId(order.ProductId);
        var componentId = repo.SeedProduct("STOK-H", "Sentetik hammadde", 4m);
        repo.SeedBom(order.ProductId, componentId, 2m);
        await stock.CreateMovementAsync(new(warehouseId, componentId, StockMovementType.PurchaseIn, rawStock,
            4m, null, null, null, null), "seed", Token);
        var supervisor = new ProductionActor("supervisor", false, true);
        order.Shift.Supervisors.Add(new ShiftSupervisor { ShiftId = order.Shift.Id, UserId = supervisor.Id });
        await service.ConfigureInventoryAsync(new(order.Id, warehouseId, order.ActivityVersion, supervisor), Token);
        return (service, stock, warehouseId, componentId, supervisor);
    }
}
