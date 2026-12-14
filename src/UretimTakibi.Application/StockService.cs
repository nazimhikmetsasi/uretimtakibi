using UretimTakibi.Domain;

namespace UretimTakibi.Application;

// --- DTOs ---
public record SaveWarehouse(string Code, string Name, string? Location, string? ResponsiblePerson);
public record WarehouseSummary(Guid Id, string Code, string Name, string? Location, string? ResponsiblePerson, bool IsActive);
public record WarehouseDetail(Guid Id, string Code, string Name, string? Location, string? ResponsiblePerson, bool IsActive, DateTimeOffset CreatedAt);

public record SaveStockMovement(Guid WarehouseId, Guid ProductId, StockMovementType Type,
    decimal Quantity, decimal UnitPrice, string? DocumentNo, string? ReferenceType, Guid? ReferenceId, string? Notes);
public record SaveTransfer(Guid SourceWarehouseId, Guid TargetWarehouseId, Guid ProductId,
    decimal Quantity, string? DocumentNo, string? Notes);
public record StockMovementSummary(Guid Id, DateTimeOffset MovementDate, string? DocumentNo,
    Guid WarehouseId, string WarehouseCode, string WarehouseName,
    Guid ProductId, string ProductCode, string ProductName,
    StockMovementType Type, decimal Quantity, decimal UnitPrice, decimal TotalAmount,
    Guid? TransferGroupId, string? Notes, string CreatedBy);

public record StockBalanceSummary(Guid WarehouseId, string WarehouseCode, string WarehouseName,
    Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitCost, decimal TotalValue, decimal? MinStockLevel, bool IsBelowMin)
{
    public decimal ReservedQuantity { get; init; }
    public decimal AvailableQuantity => Quantity - ReservedQuantity;
}

public record PendingMovementSummary(Guid Id, Guid? ShiftProductionId,
    string WarehouseCode, string ProductCode, string ProductName,
    StockMovementType Type, decimal Quantity, decimal UnitPrice,
    PendingMovementStatus Status, DateTimeOffset CreatedAt);

// --- Repository ---
public interface IStockRepository
{
    Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? search, bool activeOnly, CancellationToken token);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token);
    Task<bool> WarehouseCodeExistsAsync(string code, Guid? excludeId, CancellationToken token);
    Task AddWarehouseAsync(Warehouse warehouse, CancellationToken token);

    Task AddMovementAsync(StockMovement movement, CancellationToken token);
    Task<IReadOnlyList<StockMovement>> ListMovementsAsync(Guid? warehouseId, Guid? productId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken token);

    Task<StockBalance?> GetBalanceAsync(Guid warehouseId, Guid productId, CancellationToken token);
    Task<IReadOnlyList<StockBalance>> GetBalancesAsync(Guid? warehouseId, Guid? productId, bool belowMinOnly, CancellationToken token);
    Task AddBalanceAsync(StockBalance balance, CancellationToken token);

    Task AddPendingAsync(PendingStockMovement pending, CancellationToken token);
    Task<PendingStockMovement?> GetPendingAsync(Guid id, CancellationToken token);
    Task<IReadOnlyList<PendingStockMovement>> ListPendingAsync(PendingMovementStatus? status, CancellationToken token);

    Task<Product?> GetProductAsync(Guid id, CancellationToken token);
    Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token);

    Task SaveAsync(CancellationToken token);
}

// --- Service ---
public sealed class StockService(IStockRepository repository, TimeProvider clock)
{
    public const int MaxWarehouseCodeLength = 20;
    public const int MaxWarehouseNameLength = 120;

    // Warehouse

    public async Task<IReadOnlyList<WarehouseSummary>> ListWarehousesAsync(string? search = null, bool activeOnly = true, CancellationToken token = default)
    {
        var list = await repository.ListWarehousesAsync(search, activeOnly, token);
        return list.Select(w => new WarehouseSummary(w.Id, w.Code, w.Name, w.Location, w.ResponsiblePerson, w.IsActive)).ToArray();
    }

    public async Task<WarehouseDetail?> GetWarehouseAsync(Guid id, CancellationToken token = default)
    {
        var w = await repository.GetWarehouseAsync(id, token);
        return w is null ? null : new WarehouseDetail(w.Id, w.Code, w.Name, w.Location, w.ResponsiblePerson, w.IsActive, w.CreatedAt);
    }

    public async Task<Guid> CreateWarehouseAsync(SaveWarehouse input, CancellationToken token = default)
    {
        ValidateWarehouse(input);
        if (await repository.WarehouseCodeExistsAsync(input.Code.Trim(), null, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' depo kodu zaten kullanılıyor.");

        var warehouse = new Warehouse
        {
            Id = Guid.CreateVersion7(),
            Code = input.Code.Trim(),
            Name = input.Name.Trim(),
            Location = input.Location?.Trim(),
            ResponsiblePerson = input.ResponsiblePerson?.Trim(),
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddWarehouseAsync(warehouse, token);
        await repository.SaveAsync(token);
        return warehouse.Id;
    }

    public async Task UpdateWarehouseAsync(Guid id, SaveWarehouse input, CancellationToken token = default)
    {
        ValidateWarehouse(input);
        var warehouse = await repository.GetWarehouseAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Depo bulunamadı.");
        if (await repository.WarehouseCodeExistsAsync(input.Code.Trim(), id, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' depo kodu zaten kullanılıyor.");

        warehouse.Code = input.Code.Trim();
        warehouse.Name = input.Name.Trim();
        warehouse.Location = input.Location?.Trim();
        warehouse.ResponsiblePerson = input.ResponsiblePerson?.Trim();
        await repository.SaveAsync(token);
    }

    // Stock Movement

    public async Task<Guid> CreateMovementAsync(SaveStockMovement input, string createdBy, CancellationToken token = default)
    {
        if (input.Type is StockMovementType.ProductionReturn or StockMovementType.ProductionCorrectionOut)
            throw new ProductionRuleException(ProductionError.Forbidden, "Üretim stok düzeltmesini ilgili iş emrinden yap.");

        var id = await StageMovementAsync(input, createdBy, token);
        await repository.SaveAsync(token);
        return id;
    }

    internal Task<Warehouse?> FindWarehouseAsync(Guid id, CancellationToken token) => repository.GetWarehouseAsync(id, token);

    internal Task<BomHeader?> FindActiveBomAsync(Guid productId, CancellationToken token) =>
        repository.GetActiveBomAsync(productId, token);

    internal Task<StockBalance?> FindBalanceAsync(Guid warehouseId, Guid productId, CancellationToken token) =>
        repository.GetBalanceAsync(warehouseId, productId, token);

    internal async Task<Guid> StageMovementAsync(SaveStockMovement input, string createdBy, CancellationToken token)
    {
        if (input.Quantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
        if (input.UnitPrice < 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Birim fiyat negatif olamaz.");

        var balance = await repository.GetBalanceAsync(input.WarehouseId, input.ProductId, token);

        if (IsOutbound(input.Type))
        {
            if (balance is null || balance.AvailableQuantity < input.Quantity)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Yetersiz stok bakiyesi.");
        }

        var movement = new StockMovement
        {
            Id = Guid.CreateVersion7(),
            MovementDate = clock.GetUtcNow(),
            DocumentNo = input.DocumentNo?.Trim(),
            WarehouseId = input.WarehouseId,
            ProductId = input.ProductId,
            Type = input.Type,
            Quantity = input.Quantity,
            UnitPrice = input.UnitPrice,
            ReferenceType = input.ReferenceType?.Trim(),
            ReferenceId = input.ReferenceId,
            Notes = input.Notes?.Trim(),
            CreatedBy = createdBy,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddMovementAsync(movement, token);
        balance ??= await CreateBalanceAsync(input.WarehouseId, input.ProductId, token);
        ApplyBalanceChange(balance, input.Type, input.Quantity, input.UnitPrice);
        return movement.Id;
    }

    public async Task<Guid> CreateTransferAsync(SaveTransfer input, string createdBy, CancellationToken token = default)
    {
        if (input.Quantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
        if (input.SourceWarehouseId == input.TargetWarehouseId)
            throw new ProductionRuleException(ProductionError.Conflict, "Kaynak ve hedef depo aynı olamaz.");

        var sourceBalance = await repository.GetBalanceAsync(input.SourceWarehouseId, input.ProductId, token);
        if (sourceBalance is null || sourceBalance.AvailableQuantity < input.Quantity)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Kaynak depoda yetersiz stok.");

        var transferGroupId = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        var unitPrice = sourceBalance.UnitCost;

        var outMovement = new StockMovement
        {
            Id = Guid.CreateVersion7(),
            MovementDate = now,
            DocumentNo = input.DocumentNo?.Trim(),
            WarehouseId = input.SourceWarehouseId,
            ProductId = input.ProductId,
            Type = StockMovementType.TransferOut,
            Quantity = input.Quantity,
            UnitPrice = unitPrice,
            TransferGroupId = transferGroupId,
            ReferenceType = "Transfer",
            Notes = input.Notes?.Trim(),
            CreatedBy = createdBy,
            CreatedAt = now
        };
        var inMovement = new StockMovement
        {
            Id = Guid.CreateVersion7(),
            MovementDate = now,
            DocumentNo = input.DocumentNo?.Trim(),
            WarehouseId = input.TargetWarehouseId,
            ProductId = input.ProductId,
            Type = StockMovementType.TransferIn,
            Quantity = input.Quantity,
            UnitPrice = unitPrice,
            TransferGroupId = transferGroupId,
            ReferenceType = "Transfer",
            Notes = input.Notes?.Trim(),
            CreatedBy = createdBy,
            CreatedAt = now
        };

        await repository.AddMovementAsync(outMovement, token);
        await repository.AddMovementAsync(inMovement, token);
        await UpdateBalance(input.SourceWarehouseId, input.ProductId, StockMovementType.TransferOut, input.Quantity, unitPrice, token);
        await UpdateBalance(input.TargetWarehouseId, input.ProductId, StockMovementType.TransferIn, input.Quantity, unitPrice, token);
        await repository.SaveAsync(token);
        return transferGroupId;
    }

    public async Task<IReadOnlyList<StockMovementSummary>> ListMovementsAsync(
        Guid? warehouseId = null, Guid? productId = null,
        DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken token = default)
    {
        var list = await repository.ListMovementsAsync(warehouseId, productId, from, to, token);
        return list.Select(m => new StockMovementSummary(
            m.Id, m.MovementDate, m.DocumentNo,
            m.WarehouseId, m.Warehouse.Code, m.Warehouse.Name,
            m.ProductId, m.Product.Code, m.Product.Name,
            m.Type, m.Quantity, m.UnitPrice, m.Quantity * m.UnitPrice,
            m.TransferGroupId, m.Notes, m.CreatedBy)).ToArray();
    }

    // Balance

    public async Task<IReadOnlyList<StockBalanceSummary>> GetBalancesAsync(
        Guid? warehouseId = null, Guid? productId = null, bool belowMinOnly = false, CancellationToken token = default)
    {
        var list = await repository.GetBalancesAsync(warehouseId, productId, belowMinOnly, token);
        return list.Select(b => new StockBalanceSummary(
            b.WarehouseId, b.Warehouse.Code, b.Warehouse.Name,
            b.ProductId, b.Product.Code, b.Product.Name,
            b.Quantity, b.UnitCost, b.Quantity * b.UnitCost,
            b.Product.MinStockLevel,
            b.Product.MinStockLevel.HasValue && b.AvailableQuantity < b.Product.MinStockLevel.Value)
        {
            ReservedQuantity = b.ReservedQuantity
        }).ToArray();
    }

    // MES Pending

    public async Task CreatePendingFromProductionAsync(Guid shiftProductionId, Guid warehouseId, Guid productId, CancellationToken token = default)
    {
        var product = await repository.GetProductAsync(productId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Ürün bulunamadı.");
        var bom = await repository.GetActiveBomAsync(productId, token);
        var now = clock.GetUtcNow();

        await repository.AddPendingAsync(new PendingStockMovement
        {
            Id = Guid.CreateVersion7(),
            ShiftProductionId = shiftProductionId,
            WarehouseId = warehouseId,
            ProductId = productId,
            Type = StockMovementType.ProductionIn,
            Quantity = 1,
            UnitPrice = product.UnitCost ?? 0,
            CreatedAt = now
        }, token);

        if (bom is not null)
        {
            foreach (var line in bom.Lines)
            {
                await repository.AddPendingAsync(new PendingStockMovement
                {
                    Id = Guid.CreateVersion7(),
                    ShiftProductionId = shiftProductionId,
                    WarehouseId = warehouseId,
                    ProductId = line.ComponentId,
                    Type = StockMovementType.ProductionOut,
                    Quantity = line.Quantity,
                    UnitPrice = line.Component.UnitCost ?? 0,
                    CreatedAt = now
                }, token);
            }
        }
        await repository.SaveAsync(token);
    }

    public async Task ApprovePendingAsync(Guid id, string approvedBy, decimal? adjustedQuantity = null, CancellationToken token = default)
    {
        var pending = await repository.GetPendingAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Bekleyen hareket bulunamadı.");
        if (pending.Status != PendingMovementStatus.Pending)
            throw new ProductionRuleException(ProductionError.Conflict, "Bu hareket zaten işlenmiş.");

        var quantity = adjustedQuantity ?? pending.Quantity;
        if (quantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");

        if (IsOutbound(pending.Type))
        {
            var balance = await repository.GetBalanceAsync(pending.WarehouseId, pending.ProductId, token);
            if (balance is null || balance.AvailableQuantity < quantity)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Yetersiz stok bakiyesi.");
        }

        var movement = new StockMovement
        {
            Id = Guid.CreateVersion7(),
            MovementDate = clock.GetUtcNow(),
            WarehouseId = pending.WarehouseId,
            ProductId = pending.ProductId,
            Type = pending.Type,
            Quantity = quantity,
            UnitPrice = pending.UnitPrice,
            ReferenceType = "Production",
            ReferenceId = pending.ShiftProductionId,
            CreatedBy = approvedBy,
            CreatedAt = clock.GetUtcNow()
        };
        await repository.AddMovementAsync(movement, token);
        await UpdateBalance(pending.WarehouseId, pending.ProductId, pending.Type, quantity, pending.UnitPrice, token);

        pending.Status = PendingMovementStatus.Approved;
        pending.ApprovedBy = approvedBy;
        pending.ApprovedAt = clock.GetUtcNow();
        if (adjustedQuantity.HasValue) pending.Quantity = adjustedQuantity.Value;
        await repository.SaveAsync(token);
    }

    public async Task RejectPendingAsync(Guid id, string approvedBy, string? reason = null, CancellationToken token = default)
    {
        var pending = await repository.GetPendingAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Bekleyen hareket bulunamadı.");
        if (pending.Status != PendingMovementStatus.Pending)
            throw new ProductionRuleException(ProductionError.Conflict, "Bu hareket zaten işlenmiş.");

        pending.Status = PendingMovementStatus.Rejected;
        pending.ApprovedBy = approvedBy;
        pending.ApprovedAt = clock.GetUtcNow();
        pending.RejectionReason = reason?.Trim();
        await repository.SaveAsync(token);
    }

    public async Task<IReadOnlyList<PendingMovementSummary>> ListPendingAsync(PendingMovementStatus? status = null, CancellationToken token = default)
    {
        var list = await repository.ListPendingAsync(status, token);
        return list.Select(p => new PendingMovementSummary(
            p.Id, p.ShiftProductionId, p.Warehouse.Code, p.Product.Code, p.Product.Name,
            p.Type, p.Quantity, p.UnitPrice, p.Status, p.CreatedAt)).ToArray();
    }

    // Private

    private async Task UpdateBalance(Guid warehouseId, Guid productId, StockMovementType type, decimal quantity, decimal unitPrice, CancellationToken token)
    {
        var balance = await repository.GetBalanceAsync(warehouseId, productId, token)
            ?? await CreateBalanceAsync(warehouseId, productId, token);
        ApplyBalanceChange(balance, type, quantity, unitPrice);
    }

    private async Task<StockBalance> CreateBalanceAsync(Guid warehouseId, Guid productId, CancellationToken token)
    {
        var balance = new StockBalance
        {
            Id = Guid.CreateVersion7(),
            WarehouseId = warehouseId,
            ProductId = productId
        };
        await repository.AddBalanceAsync(balance, token);
        return balance;
    }

    private static void ApplyBalanceChange(StockBalance balance, StockMovementType type, decimal quantity, decimal unitPrice)
    {
        if (IsOutbound(type))
        {
            balance.Quantity -= quantity;
        }
        else
        {
            var totalExisting = balance.Quantity * balance.UnitCost;
            var totalNew = quantity * unitPrice;
            var newQuantity = balance.Quantity + quantity;
            balance.UnitCost = newQuantity > 0 ? (totalExisting + totalNew) / newQuantity : 0;
            balance.Quantity = newQuantity;
        }
    }

    private static bool IsOutbound(StockMovementType type) =>
        type is StockMovementType.SaleOut or StockMovementType.ProductionOut
            or StockMovementType.TransferOut or StockMovementType.Scrap or StockMovementType.ProductionCorrectionOut;

    private static void ValidateWarehouse(SaveWarehouse input)
    {
        if (string.IsNullOrWhiteSpace(input.Code))
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Depo kodu boş olamaz.");
        if (input.Code.Length > MaxWarehouseCodeLength)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, $"Depo kodu en fazla {MaxWarehouseCodeLength} karakter.");
        if (string.IsNullOrWhiteSpace(input.Name))
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Depo adı boş olamaz.");
        if (input.Name.Length > MaxWarehouseNameLength)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, $"Depo adı en fazla {MaxWarehouseNameLength} karakter.");
    }
}
