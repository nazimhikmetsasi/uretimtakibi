using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record ConfigureWorkOrderInventory(Guid OrderId, Guid WarehouseId, int ExpectedActivityVersion, ProductionActor Actor);
public sealed record ReconcileWorkOrderInventory(Guid OrderId, int ExpectedActivityVersion, ProductionActor Actor);

public sealed record ProductionInventoryMaterial(string Code, string Name, decimal PlannedQuantity, decimal ConsumedQuantity);
public sealed record ProductionInventoryDetails(bool Required, bool CanConfigure, Guid? WarehouseId, string? WarehouseName,
    DateTimeOffset? ReservedAt, DateTimeOffset? PostedAt, long PostedGood, long HeldGood,
    decimal MaterialCost, decimal LaborCost, decimal? FinishedUnitCost, bool PendingReconciliation, bool CanReconcile,
    IReadOnlyList<ProductionInventoryMaterial> Materials)
{
    public static ProductionInventoryDetails Empty { get; } =
        new(false, false, null, null, null, null, 0, 0, 0, 0, null, false, false, []);
}

public sealed partial class ProductionService
{
    public Task ConfigureInventoryAsync(ConfigureWorkOrderInventory command, CancellationToken token = default) =>
        repository.ChangeAsync(command.OrderId, async (order, ct) =>
        {
            if (!IsAssignedSupervisor(order.Shift, command.Actor))
                throw Forbidden("Depo seçmek için bu vardiyaya atanmış sorumlu olmalısın.");
            if (order.StartedAt is not null || order.ClosedAt is not null)
                throw Conflict("Üretim deposu iş emri başlamadan önce seçilmeli.");
            if (order.ActivityVersion != command.ExpectedActivityVersion)
                throw Conflict("İş emri değişti. Depo seçmeden önce sayfayı yenile.");
            if (order.Product.Unit != ProductUnit.Piece)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Stok bağlantılı iş emrinde mamul birimi adet olmalı.");

            var warehouse = await GetActiveInventoryWarehouseAsync(command.WarehouseId, ct);
            if (order.Inventory?.WarehouseId == warehouse.Id)
                return true;

            order.Inventory ??= new WorkOrderInventory { WorkOrderId = order.Id };
            order.Inventory.WarehouseId = warehouse.Id;
            order.Inventory.Warehouse = warehouse;
            order.ActivityVersion++;
            return true;
        }, token);

    public Task ReconcileInventoryAsync(ReconcileWorkOrderInventory command, CancellationToken token = default) =>
        repository.ChangeAsync(command.OrderId, async (order, ct) =>
        {
            if (!IsAssignedSupervisor(order.Shift, command.Actor))
                throw Forbidden("Stoku eşitlemek için bu vardiyaya atanmış sorumlu olmalısın.");
            if (order.ClosedAt is null || order.Inventory is not { PostedAt: not null } inventory)
                throw Conflict("Stok eşitleme için iş emri kapanmış ve stoğa işlenmiş olmalı.");
            if (order.ActivityVersion != command.ExpectedActivityVersion)
                throw Conflict("İş emri değişti. Stok eşitlemeden önce sayfayı yenile.");

            if (await PostInventoryAsync(order, inventory, inventory.LaborCost, command.Actor.Id, clock.GetUtcNow(), ct))
                order.ActivityVersion++;
            return true;
        }, token);

    private async Task ReserveOrderMaterialsAsync(WorkOrder order, DateTimeOffset now, CancellationToken token)
    {
        if (order.Inventory is not { } inventory)
        {
            if (order.RequiresInventoryControl)
                throw Conflict("İş emrini başlatmadan önce vardiya sorumlusu üretim deposunu seçmeli.");
            return;
        }
        if (inventory.ReservedAt is not null)
            return;

        var stock = InventoryStock();
        await GetActiveInventoryWarehouseAsync(inventory.WarehouseId, token);
        var bom = await stock.FindActiveBomAsync(order.ProductId, token);
        if (bom is null || bom.ValidFrom > now || bom.Lines.Count == 0)
            throw Conflict("Mamulün geçerli ve dolu bir ürün ağacı olmalı.");

        var reservations = new List<(WorkOrderMaterialReservation Material, StockBalance Balance)>();
        foreach (var group in bom.Lines.GroupBy(line => line.ComponentId).OrderBy(group => group.Key))
        {
            var component = group.First().Component;
            if (component.Id == order.ProductId || group.Any(line => line.Quantity <= 0))
                throw Conflict("Ürün ağacı hatalı bileşen veya miktar içeriyor.");

            var perUnit = group.Sum(line => line.Quantity);
            var quantity = InventoryQuantity(perUnit, order.TargetQuantity);
            if (await stock.FindBalanceAsync(inventory.WarehouseId, component.Id, token) is not { } balance
                || balance.AvailableQuantity < quantity)
                throw new ProductionRuleException(ProductionError.InvalidQuantity,
                    $"Üretim deposunda {component.Code} için yeterli serbest stok yok.");

            reservations.Add((new WorkOrderMaterialReservation
            {
                WorkOrderId = order.Id,
                ProductId = component.Id,
                Product = component,
                QuantityPerUnit = perUnit,
                PlannedQuantity = quantity
            }, balance));
        }

        foreach (var reservation in reservations)
        {
            reservation.Balance.ReservedQuantity += reservation.Material.PlannedQuantity;
            inventory.Materials.Add(reservation.Material);
        }
        inventory.BomId = bom.Id;
        inventory.ReservedAt = now;
    }

    private async Task<bool> PostInventoryAsync(WorkOrder order, WorkOrderInventory inventory, decimal laborCost,
        string actor, DateTimeOffset now, CancellationToken token)
    {
        if (inventory.ReservedAt is null)
            throw Conflict("Stok hareketi için iş emrinin hammadde rezervasyonu bulunmalı.");

        foreach (var materialId in order.PartLots.Where(lot => lot.Reports.Count != 0)
                     .Select(lot => lot.MaterialLotId).Distinct().Order())
        {
            // Share the material lock with quality before deciding which output can enter stock.
            await repository.GetMaterialAsync(materialId, token);
        }
        var firstPosting = inventory.PostedAt is null;
        var shipped = firstPosting ? new Dictionary<Guid, long>()
            : await repository.GetShippedLotQuantitiesAsync(order.Id, token);
        var counts = CountInventoryOutput(order, shipped);
        if (!firstPosting && inventory.PostedGood == counts.EligibleGood && inventory.PostedProcessed == counts.Processed)
            return false;

        var stock = InventoryStock();
        await GetActiveInventoryWarehouseAsync(inventory.WarehouseId, token);
        var inputs = new List<MaterialConsumption>();
        foreach (var entry in inventory.Materials.OrderBy(line => line.ProductId))
        {
            var required = InventoryQuantity(entry.QuantityPerUnit, counts.Processed);
            var balance = await stock.FindBalanceAsync(inventory.WarehouseId, entry.ProductId, token)
                ?? throw Conflict($"Üretim deposunda {entry.Product.Code} bakiyesi bulunamadı.");
            var release = firstPosting ? entry.PlannedQuantity : 0m;
            var delta = required - entry.PostedQuantity;
            if (balance.ReservedQuantity < release)
                throw Conflict($"Üretim deposundaki {entry.Product.Code} rezervasyonu değişti.");
            if (delta > balance.AvailableQuantity + release)
                throw new ProductionRuleException(ProductionError.InvalidQuantity,
                    $"Üretim deposunda {entry.Product.Code} tüketimi için yeterli serbest stok yok.");
            inputs.Add(new(entry, balance, required, release, delta, entry.UnitCost ?? balance.UnitCost));
        }

        var goodDelta = counts.EligibleGood - inventory.PostedGood;
        var finishedBalance = await stock.FindBalanceAsync(inventory.WarehouseId, order.ProductId, token);
        if (goodDelta < 0 && (finishedBalance?.AvailableQuantity ?? 0m) < -goodDelta)
            throw new ProductionRuleException(ProductionError.InvalidQuantity,
                "Mamul stok farkı için yeterli serbest bakiye yok. Depo hareketlerini kontrol et.");

        var materialCost = decimal.Round(inputs.Sum(item => item.Quantity * item.UnitCost), 2, MidpointRounding.AwayFromZero);
        var finishedCost = counts.EligibleGood > 0
            ? decimal.Round((materialCost + laborCost) / counts.EligibleGood, 4, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        if (materialCost >= 10_000_000_000_000_000m || finishedCost >= 100_000_000_000_000m)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Üretim maliyeti stok kaydının sayı aralığını aşıyor.");

        var documentNo = order.Number.Length <= 30 ? order.Number : null;
        foreach (var input in inputs)
        {
            input.Balance.ReservedQuantity -= input.Release;
            if (input.Delta != 0)
            {
                var type = input.Delta > 0 ? StockMovementType.ProductionOut : StockMovementType.ProductionReturn;
                await stock.StageMovementAsync(new(inventory.WarehouseId, input.Line.ProductId, type,
                    Math.Abs(input.Delta), input.UnitCost, documentNo, nameof(WorkOrder), order.Id, null), actor, token);
            }
            input.Line.PostedQuantity = input.Quantity;
            input.Line.UnitCost = input.UnitCost;
        }

        if (goodDelta != 0)
        {
            var type = goodDelta > 0 ? StockMovementType.ProductionIn : StockMovementType.ProductionCorrectionOut;
            var price = goodDelta > 0 ? finishedCost!.Value : finishedBalance!.UnitCost;
            await stock.StageMovementAsync(new(inventory.WarehouseId, order.ProductId, type,
                Math.Abs(goodDelta), price, documentNo, nameof(WorkOrder), order.Id, null), actor, token);
        }
        inventory.PostedAt = now;
        inventory.PostedProcessed = counts.Processed;
        inventory.PostedGood = counts.EligibleGood;
        inventory.MaterialCost = materialCost;
        inventory.LaborCost = laborCost;
        inventory.FinishedUnitCost = finishedCost;
        return true;
    }

    private async Task<ProductionInventoryDetails> GetInventoryDetailsAsync(WorkOrder order, ProductionActor? actor, CancellationToken token)
    {
        var supervisor = actor is not null && IsAssignedSupervisor(order.Shift, actor);
        var canConfigure = supervisor && order.StartedAt is null && order.ClosedAt is null;
        if (order.Inventory is not { } inventory)
            return ProductionInventoryDetails.Empty with { Required = order.RequiresInventoryControl, CanConfigure = canConfigure };

        var shipped = inventory.PostedAt is null ? new Dictionary<Guid, long>()
            : await repository.GetShippedLotQuantitiesAsync(order.Id, token);
        var counts = CountInventoryOutput(order, shipped);
        var pending = inventory.PostedAt is not null
            && (inventory.PostedGood != counts.EligibleGood || inventory.PostedProcessed != counts.Processed);
        return new(true, canConfigure, inventory.WarehouseId, inventory.Warehouse.Name, inventory.ReservedAt, inventory.PostedAt,
            inventory.PostedGood, counts.HeldGood, inventory.MaterialCost, inventory.LaborCost, inventory.FinishedUnitCost,
            pending, supervisor && pending && order.ClosedAt is not null, inventory.Materials
                .OrderBy(line => line.Product.Code)
                .Select(line => new ProductionInventoryMaterial(line.Product.Code, line.Product.Name, line.PlannedQuantity, line.PostedQuantity))
                .ToArray());
    }

    internal static InventoryOutput CountInventoryOutput(WorkOrder order, IReadOnlyDictionary<Guid, long> shipped)
    {
        var eligible = 0L;
        var held = 0L;
        var processed = 0L;
        foreach (var lot in order.PartLots)
        {
            var good = 0L;
            foreach (var report in lot.Reports)
            {
                var amounts = ProductionReportQuantities.From(report);
                processed += (long)amounts.Good + amounts.Scrap;
                good += amounts.Good;
            }
            var dispatched = shipped.GetValueOrDefault(lot.Id);
            // Dispatch already posted the stock exit. Keep the corresponding production credit.
            if (IsHeldForQuality(lot))
            {
                held += Math.Max(0, good - dispatched);
                eligible += dispatched;
            }
            else
            {
                eligible += Math.Max(good, dispatched);
            }
        }
        return new(eligible, held, processed);
    }

    private static decimal InventoryQuantity(decimal perUnit, long quantity)
    {
        var result = decimal.Round(perUnit * quantity, 6, MidpointRounding.ToPositiveInfinity);
        if (perUnit >= 1_000_000_000_000m || result >= 1_000_000_000_000m)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "BOM miktarı stok kaydının sayı aralığını aşıyor.");
        return result;
    }

    private async Task<Warehouse> GetActiveInventoryWarehouseAsync(Guid id, CancellationToken token) =>
        await InventoryStock().FindWarehouseAsync(id, token) is { IsActive: true } warehouse
            ? warehouse
            : throw new ProductionRuleException(ProductionError.NotFound, "Aktif üretim deposu bulunamadı.");

    private StockService InventoryStock() =>
        inventoryStock ?? throw new InvalidOperationException("Üretim stok hizmeti yapılandırılmamış.");

    private sealed record MaterialConsumption(WorkOrderMaterialReservation Line, StockBalance Balance,
        decimal Quantity, decimal Release, decimal Delta, decimal UnitCost);
    internal readonly record struct InventoryOutput(long EligibleGood, long HeldGood, long Processed);
}
