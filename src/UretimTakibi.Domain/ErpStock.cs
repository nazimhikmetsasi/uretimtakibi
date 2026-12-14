namespace UretimTakibi.Domain;

public enum StockMovementType
{
    PurchaseIn = 1,
    ProductionIn = 2,
    TransferIn = 3,
    SaleOut = 4,
    ProductionOut = 5,
    TransferOut = 6,
    Scrap = 7,
    ProductionReturn = 8,
    ProductionCorrectionOut = 9
}

public enum PendingMovementStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public sealed class Warehouse
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Location { get; set; }
    public string? ResponsiblePerson { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class StockMovement
{
    public Guid Id { get; init; }
    public DateTimeOffset MovementDate { get; init; }
    public string? DocumentNo { get; set; }
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; set; } = null!;
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public StockMovementType Type { get; init; }
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public Guid? TransferGroupId { get; init; }
    public string? ReferenceType { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class StockBalance
{
    public Guid Id { get; init; }
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; set; } = null!;
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity => Quantity - ReservedQuantity;
}

public sealed class PendingStockMovement
{
    public Guid Id { get; init; }
    public Guid? ShiftProductionId { get; init; }
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; set; } = null!;
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public StockMovementType Type { get; init; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public PendingMovementStatus Status { get; set; } = PendingMovementStatus.Pending;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}
