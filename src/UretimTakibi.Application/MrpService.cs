using UretimTakibi.Domain;

namespace UretimTakibi.Application;

// DTOs
public record MrpRunSummary(Guid Id, DateTimeOffset RunDate, MrpRunStatus Status, int SuggestionCount, string CreatedBy);
public record MrpRunDetail(Guid Id, DateTimeOffset RunDate, MrpRunStatus Status, string? Notes, string CreatedBy,
    DateTimeOffset CreatedAt, IReadOnlyList<MrpSuggestionDto> Suggestions);
public record MrpSuggestionDto(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    MrpSuggestionType Type, decimal RequiredQuantity, decimal CurrentStock,
    decimal NetRequirement, decimal SuggestedQuantity, DateTimeOffset NeededBy, bool IsActioned);

public record ProductionOrderSummary(Guid Id, string OrderNo, string ProductCode, string ProductName,
    decimal PlannedQuantity, decimal CompletedQuantity, ProductionOrderStatus Status,
    DateTimeOffset PlannedStart, DateTimeOffset PlannedEnd);
public record ProductionOrderDetail(Guid Id, string OrderNo, Guid ProductId, string ProductCode, string ProductName,
    Guid? SalesOrderId, string? SalesOrderNo, decimal PlannedQuantity, decimal CompletedQuantity,
    ProductionOrderStatus Status, DateTimeOffset PlannedStart, DateTimeOffset PlannedEnd,
    DateTimeOffset? ActualStart, DateTimeOffset? ActualEnd, string? Notes, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<ProductionOrderMaterialDto> Materials);
public record ProductionOrderMaterialDto(Guid Id, string ComponentCode, string ComponentName,
    decimal RequiredQuantity, decimal IssuedQuantity);

public record CapacitySlotDto(Guid Id, Guid LineId, string LineCode, string LineName,
    DateOnly SlotDate, decimal AvailableHours, decimal PlannedHours, decimal RemainingHours);

public record SaveProductionOrder(Guid ProductId, Guid? SalesOrderId, decimal PlannedQuantity,
    DateTimeOffset PlannedStart, DateTimeOffset PlannedEnd, string? Notes);

// Repository
public interface IMrpRepository
{
    Task<MrpRun?> GetRunAsync(Guid id, CancellationToken token);
    Task<IReadOnlyList<MrpRun>> ListRunsAsync(CancellationToken token);
    Task AddRunAsync(MrpRun run, CancellationToken token);

    Task<ProductionOrder?> GetProductionOrderAsync(Guid id, CancellationToken token);
    Task<IReadOnlyList<ProductionOrder>> ListProductionOrdersAsync(CancellationToken token);
    Task AddProductionOrderAsync(ProductionOrder order, CancellationToken token);
    Task<int> GetNextProductionOrderSeqAsync(DateTimeOffset date, CancellationToken token);

    Task<IReadOnlyList<CapacitySlot>> ListCapacitySlotsAsync(Guid? lineId, DateOnly from, DateOnly to, CancellationToken token);
    Task<CapacitySlot?> GetCapacitySlotAsync(Guid lineId, DateOnly date, CancellationToken token);
    Task AddCapacitySlotAsync(CapacitySlot slot, CancellationToken token);

    Task<IReadOnlyList<SalesOrder>> GetConfirmedSalesOrdersAsync(CancellationToken token);
    Task<BomHeader?> GetActiveBomAsync(Guid productId, DateTimeOffset asOf, CancellationToken token);
    Task<IReadOnlyList<ProductionLine>> ListLinesAsync(CancellationToken token);

    Task SaveAsync(CancellationToken token);
}

// Service
public sealed class MrpService(IMrpRepository repository, StockService stockService, TimeProvider clock)
{
    public async Task<IReadOnlyList<MrpRunSummary>> ListRunsAsync(CancellationToken token = default)
    {
        var runs = await repository.ListRunsAsync(token);
        return runs.Select(r => new MrpRunSummary(r.Id, r.RunDate, r.Status, r.Suggestions.Count, r.CreatedBy)).ToList();
    }

    public async Task<MrpRunDetail?> GetRunAsync(Guid id, CancellationToken token = default)
    {
        var r = await repository.GetRunAsync(id, token);
        if (r is null) return null;
        return new MrpRunDetail(r.Id, r.RunDate, r.Status, r.Notes, r.CreatedBy, r.CreatedAt,
            r.Suggestions.Select(s => new MrpSuggestionDto(s.Id, s.ProductId,
                s.Product.Code, s.Product.Name, s.Type, s.RequiredQuantity, s.CurrentStock,
                s.NetRequirement, s.SuggestedQuantity, s.NeededBy, s.IsActioned)).ToList());
    }

    public async Task<MrpRun> RunMrpAsync(string createdBy, CancellationToken token = default)
    {
        var now = clock.GetUtcNow();
        var run = new MrpRun
        {
            Id = Guid.CreateVersion7(),
            RunDate = now,
            CreatedBy = createdBy,
            CreatedAt = now
        };

        var orders = await repository.GetConfirmedSalesOrdersAsync(token);
        var suggestions = new List<MrpSuggestion>();

        // Group demand by product
        var demand = new Dictionary<Guid, (decimal qty, DateTimeOffset neededBy, Guid? salesOrderId)>();
        foreach (var order in orders)
        {
            foreach (var line in order.Lines)
            {
                var remaining = line.Quantity - line.ShippedQuantity;
                if (remaining <= 0) continue;

                if (demand.TryGetValue(line.ProductId, out var existing))
                    demand[line.ProductId] = (existing.qty + remaining,
                        existing.neededBy < (order.RequestedDeliveryDate ?? order.OrderDate) ? existing.neededBy : (order.RequestedDeliveryDate ?? order.OrderDate),
                        null);
                else
                    demand[line.ProductId] = (remaining, order.RequestedDeliveryDate ?? order.OrderDate, order.Id);
            }
        }

        // For each demanded product, check BOM and stock
        foreach (var (productId, (qty, neededBy, salesOrderId)) in demand)
        {
            var bom = await repository.GetActiveBomAsync(productId, now, token);

            if (bom is not null)
            {
                // BOM explosion: calculate component needs
                foreach (var bomLine in bom.Lines)
                {
                    var componentNeed = qty * bomLine.Quantity;
                    var balances = await stockService.GetBalancesAsync(productId: bomLine.ComponentId, token: token);
                    var currentStock = balances.Sum(b => b.Quantity);
                    var net = componentNeed - currentStock;

                    if (net > 0)
                    {
                        suggestions.Add(new MrpSuggestion
                        {
                            Id = Guid.CreateVersion7(),
                            MrpRunId = run.Id,
                            ProductId = bomLine.ComponentId,
                            Type = MrpSuggestionType.Purchase,
                            RequiredQuantity = componentNeed,
                            CurrentStock = currentStock,
                            NetRequirement = net,
                            SuggestedQuantity = net,
                            NeededBy = neededBy,
                            SalesOrderId = salesOrderId
                        });
                    }
                }

                // Production suggestion for the finished product
                var finishedBalances = await stockService.GetBalancesAsync(productId: productId, token: token);
                var finishedStock = finishedBalances.Sum(b => b.Quantity);
                var finishedNet = qty - finishedStock;

                if (finishedNet > 0)
                {
                    suggestions.Add(new MrpSuggestion
                    {
                        Id = Guid.CreateVersion7(),
                        MrpRunId = run.Id,
                        ProductId = productId,
                        Type = MrpSuggestionType.Production,
                        RequiredQuantity = qty,
                        CurrentStock = finishedStock,
                        NetRequirement = finishedNet,
                        SuggestedQuantity = finishedNet,
                        NeededBy = neededBy,
                        SalesOrderId = salesOrderId
                    });
                }
            }
            else
            {
                // No BOM — treat as direct purchase/production need
                var balances = await stockService.GetBalancesAsync(productId: productId, token: token);
                var currentStock = balances.Sum(b => b.Quantity);
                var net = qty - currentStock;

                if (net > 0)
                {
                    suggestions.Add(new MrpSuggestion
                    {
                        Id = Guid.CreateVersion7(),
                        MrpRunId = run.Id,
                        ProductId = productId,
                        Type = MrpSuggestionType.Purchase,
                        RequiredQuantity = qty,
                        CurrentStock = currentStock,
                        NetRequirement = net,
                        SuggestedQuantity = net,
                        NeededBy = neededBy,
                        SalesOrderId = salesOrderId
                    });
                }
            }
        }

        run.Suggestions.AddRange(suggestions);
        run.Status = MrpRunStatus.Completed;

        await repository.AddRunAsync(run, token);
        await repository.SaveAsync(token);
        return run;
    }

    // --- Production Orders ---

    public async Task<IReadOnlyList<ProductionOrderSummary>> ListProductionOrdersAsync(CancellationToken token = default)
    {
        var orders = await repository.ListProductionOrdersAsync(token);
        return orders.Select(o => new ProductionOrderSummary(o.Id, o.OrderNo,
            o.Product.Code, o.Product.Name, o.PlannedQuantity, o.CompletedQuantity,
            o.Status, o.PlannedStart, o.PlannedEnd)).ToList();
    }

    public async Task<ProductionOrderDetail?> GetProductionOrderAsync(Guid id, CancellationToken token = default)
    {
        var o = await repository.GetProductionOrderAsync(id, token);
        if (o is null) return null;
        return new ProductionOrderDetail(o.Id, o.OrderNo, o.ProductId, o.Product.Code, o.Product.Name,
            o.SalesOrderId, o.SalesOrder?.OrderNo, o.PlannedQuantity, o.CompletedQuantity,
            o.Status, o.PlannedStart, o.PlannedEnd, o.ActualStart, o.ActualEnd,
            o.Notes, o.CreatedBy, o.CreatedAt,
            o.Materials.Select(m => new ProductionOrderMaterialDto(m.Id,
                m.Component.Code, m.Component.Name, m.RequiredQuantity, m.IssuedQuantity)).ToList());
    }

    public async Task<ProductionOrder> CreateProductionOrderAsync(SaveProductionOrder dto, string createdBy, CancellationToken token = default)
    {
        if (dto.PlannedQuantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Planlanan miktar sıfırdan büyük olmalı.");

        var now = clock.GetUtcNow();
        var seq = await repository.GetNextProductionOrderSeqAsync(now, token);
        var orderNo = $"PO-{now:yyyyMMdd}-{seq:D4}";

        var bom = await repository.GetActiveBomAsync(dto.ProductId, now, token);

        var materials = new List<ProductionOrderMaterial>();
        if (bom is not null)
        {
            foreach (var line in bom.Lines)
            {
                materials.Add(new ProductionOrderMaterial
                {
                    Id = Guid.CreateVersion7(),
                    ComponentId = line.ComponentId,
                    RequiredQuantity = dto.PlannedQuantity * line.Quantity
                });
            }
        }

        var order = new ProductionOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = orderNo,
            ProductId = dto.ProductId,
            SalesOrderId = dto.SalesOrderId,
            BomHeaderId = bom?.Id,
            PlannedQuantity = dto.PlannedQuantity,
            Status = ProductionOrderStatus.Planned,
            PlannedStart = dto.PlannedStart,
            PlannedEnd = dto.PlannedEnd,
            Notes = dto.Notes,
            CreatedBy = createdBy,
            CreatedAt = now,
            Materials = materials
        };

        await repository.AddProductionOrderAsync(order, token);
        await repository.SaveAsync(token);
        return order;
    }

    public async Task ReleaseProductionOrderAsync(Guid id, string releasedBy, CancellationToken token = default)
    {
        var order = await repository.GetProductionOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Üretim emri bulunamadı.");
        if (order.Status != ProductionOrderStatus.Planned)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece planlanan üretim emri serbest bırakılabilir.");

        order.Status = ProductionOrderStatus.Released;
        await repository.SaveAsync(token);
    }

    public async Task StartProductionOrderAsync(Guid id, CancellationToken token = default)
    {
        var order = await repository.GetProductionOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Üretim emri bulunamadı.");
        if (order.Status != ProductionOrderStatus.Released)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece serbest bırakılmış üretim emri başlatılabilir.");

        order.Status = ProductionOrderStatus.InProgress;
        order.ActualStart = clock.GetUtcNow();
        await repository.SaveAsync(token);
    }

    public async Task CompleteProductionOrderAsync(Guid id, decimal completedQuantity, Guid warehouseId,
        string completedBy, CancellationToken token = default)
    {
        var order = await repository.GetProductionOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Üretim emri bulunamadı.");
        if (order.Status != ProductionOrderStatus.InProgress)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece devam eden üretim emri tamamlanabilir.");
        if (completedQuantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Tamamlanan miktar sıfırdan büyük olmalı.");

        order.CompletedQuantity = completedQuantity;
        order.Status = ProductionOrderStatus.Completed;
        order.ActualEnd = clock.GetUtcNow();

        // Material consumption (issue from stock)
        foreach (var mat in order.Materials)
        {
            var ratio = completedQuantity / order.PlannedQuantity;
            var issueQty = mat.RequiredQuantity * ratio;
            await stockService.CreateMovementAsync(new SaveStockMovement(
                warehouseId, mat.ComponentId, StockMovementType.ProductionOut,
                issueQty, 0, order.OrderNo, "ProductionOrder", order.Id, $"Üretim emri: {order.OrderNo}"), completedBy, token);
            mat.IssuedQuantity = issueQty;
        }

        // Finished goods into stock
        await stockService.CreateMovementAsync(new SaveStockMovement(
            warehouseId, order.ProductId, StockMovementType.ProductionIn,
            completedQuantity, 0, order.OrderNo, "ProductionOrder", order.Id, $"Üretim emri: {order.OrderNo}"), completedBy, token);

        await repository.SaveAsync(token);
    }

    public async Task CancelProductionOrderAsync(Guid id, CancellationToken token = default)
    {
        var order = await repository.GetProductionOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Üretim emri bulunamadı.");
        if (order.Status is ProductionOrderStatus.Completed or ProductionOrderStatus.Cancelled)
            throw new ProductionRuleException(ProductionError.Conflict, "Tamamlanmış veya iptal edilmiş üretim emri iptal edilemez.");

        order.Status = ProductionOrderStatus.Cancelled;
        await repository.SaveAsync(token);
    }

    // --- Capacity ---

    public async Task<IReadOnlyList<CapacitySlotDto>> ListCapacityAsync(Guid? lineId, DateOnly from, DateOnly to, CancellationToken token = default)
    {
        var slots = await repository.ListCapacitySlotsAsync(lineId, from, to, token);
        return slots.Select(s => new CapacitySlotDto(s.Id, s.LineId,
            s.Line.Code, s.Line.Name, s.SlotDate, s.AvailableHours, s.PlannedHours, s.RemainingHours)).ToList();
    }

    public async Task InitializeCapacityAsync(Guid lineId, DateOnly from, DateOnly to, decimal dailyHours, string createdBy, CancellationToken token = default)
    {
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var existing = await repository.GetCapacitySlotAsync(lineId, d, token);
            if (existing is not null)
            {
                existing.AvailableHours = dailyHours;
                continue;
            }
            await repository.AddCapacitySlotAsync(new CapacitySlot
            {
                Id = Guid.CreateVersion7(),
                LineId = lineId,
                SlotDate = d,
                AvailableHours = dailyHours
            }, token);
        }
        await repository.SaveAsync(token);
    }
}
