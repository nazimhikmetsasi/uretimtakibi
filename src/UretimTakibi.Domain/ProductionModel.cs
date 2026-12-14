namespace UretimTakibi.Domain;

public sealed class ProductionLine
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
}

public enum ProductType { RawMaterial = 1, SemiFinished = 2, Finished = 3 }
public enum ProductUnit { Piece = 1, Kg = 2, Meter = 3 }

public sealed class Product
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public decimal IdealCycleSeconds { get; init; }
    public ProductType Type { get; set; } = ProductType.Finished;
    public ProductUnit Unit { get; set; } = ProductUnit.Piece;
    public decimal? Weight { get; set; }
    public string? Category { get; set; }
    public string? Barcode { get; set; }
    public decimal? UnitCost { get; set; }
    public decimal? MinStockLevel { get; set; }
    public decimal? MinimumPurchaseQuantity { get; set; }
    public int? ProcurementLeadDays { get; set; }
}

public sealed class Shift
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public Guid? LineId { get; set; }
    public Guid? TemplateId { get; set; }
    public List<ShiftPlan> Plans { get; } = [];
    public List<ShiftSupervisor> Supervisors { get; } = [];
    public DateTimeOffset? ClosedAt { get; set; }
}

public sealed class ShiftSupervisor
{
    public Guid ShiftId { get; init; }
    public required string UserId { get; init; }
}

public sealed class MaterialLot
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public DateTimeOffset? BlockedAt { get; set; }
    public string? BlockedBy { get; set; }
    public string? BlockReason { get; set; }
}

public sealed class WorkOrder
{
    public Guid Id { get; init; }
    public required string Number { get; init; }
    public string? ExternalOrderNumber { get; init; }
    public Guid? SalesOrderLineId { get; init; }
    public bool RequiresInventoryControl { get; init; }
    public WorkOrderInventory? Inventory { get; set; }
    public Guid LineId { get; init; }
    public ProductionLine Line { get; set; } = null!;
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public Guid ShiftId { get; init; }
    public Shift Shift { get; set; } = null!;
    public int TargetQuantity { get; init; }
    public decimal IdealCycleSeconds { get; init; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public int ActivityVersion { get; set; }
    public List<PartLot> PartLots { get; } = [];
}

public sealed class PartLot
{
    public Guid Id { get; init; }
    public required string Code { get; init; }
    public int Sequence { get; init; }
    public Guid WorkOrderId { get; init; }
    public Guid MaterialLotId { get; init; }
    public MaterialLot MaterialLot { get; init; } = null!;
    public Guid OpenRequestId { get; init; }
    public Guid? PreviousPartLotId { get; init; }
    public DateTimeOffset OpenedAt { get; init; }
    public required string OpenedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? DirectBlockedAt { get; set; }
    public string? DirectBlockedBy { get; set; }
    public string? DirectBlockReason { get; set; }
    public List<ProductionReport> Reports { get; } = [];
    public PartLotReview? Review { get; set; }
}

public sealed class ProductionReport
{
    public Guid Id { get; init; }
    public Guid WorkOrderId { get; init; }
    public Guid PartLotId { get; init; }
    public Guid ShiftId { get; init; }
    public Shift Shift { get; set; } = null!;
    public Guid RequestId { get; init; }
    public int GoodQuantity { get; init; }
    public int ScrapQuantity { get; init; }
    public DateTimeOffset ProducedAt { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
    public required string RecordedBy { get; init; }
    public string? EntryReason { get; init; }
    public List<ProductionRevision> Revisions { get; } = [];
    public List<ErpProductionMessage> ErpMessages { get; } = [];
}

public sealed class ProductionRevision
{
    public Guid Id { get; init; }
    public Guid ReportId { get; init; }
    public Guid RequestId { get; init; }
    public int Version { get; init; }
    public int PreviousGood { get; init; }
    public int PreviousScrap { get; init; }
    public int AdditionalQualityScrap { get; init; }
    public int Good { get; init; }
    public int Scrap { get; init; }
    public required string Reason { get; init; }
    public required string ChangedBy { get; init; }
    public DateTimeOffset ChangedAt { get; init; }
}

public sealed class BomHeader
{
    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public int Version { get; init; }
    public DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset? ValidTo { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public required string CreatedBy { get; init; }
    public string? Notes { get; set; }
    public List<BomLine> Lines { get; init; } = [];
}

public sealed class BomLine
{
    public Guid Id { get; init; }
    public Guid BomHeaderId { get; init; }
    public Guid ComponentId { get; init; }
    public Product Component { get; set; } = null!;
    public decimal Quantity { get; init; }
    public int SortOrder { get; init; }
    public string? Notes { get; set; }
}
