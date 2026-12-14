namespace UretimTakibi.Domain;

public enum MrpRunStatus
{
    Running = 1,
    Completed = 2,
    Failed = 3
}

public enum MrpSuggestionType
{
    Purchase = 1,
    Production = 2
}

public enum ProductionOrderStatus
{
    Planned = 1,
    Released = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5
}

public sealed class MrpRun
{
    public Guid Id { get; init; }
    public DateTimeOffset RunDate { get; init; }
    public MrpRunStatus Status { get; set; } = MrpRunStatus.Running;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<MrpSuggestion> Suggestions { get; init; } = [];
}

public sealed class MrpSuggestion
{
    public Guid Id { get; init; }
    public Guid MrpRunId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public MrpSuggestionType Type { get; set; }
    public decimal RequiredQuantity { get; set; }
    public decimal CurrentStock { get; set; }
    public decimal NetRequirement { get; set; }
    public decimal SuggestedQuantity { get; set; }
    public DateTimeOffset NeededBy { get; set; }
    public Guid? SalesOrderId { get; set; }
    public bool IsActioned { get; set; }
}

public sealed class ProductionOrder
{
    public Guid Id { get; init; }
    public required string OrderNo { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public Guid? SalesOrderId { get; init; }
    public SalesOrder? SalesOrder { get; init; }
    public Guid? BomHeaderId { get; init; }
    public BomHeader? BomHeader { get; init; }
    public decimal PlannedQuantity { get; set; }
    public decimal CompletedQuantity { get; set; }
    public ProductionOrderStatus Status { get; set; } = ProductionOrderStatus.Planned;
    public DateTimeOffset PlannedStart { get; set; }
    public DateTimeOffset PlannedEnd { get; set; }
    public DateTimeOffset? ActualStart { get; set; }
    public DateTimeOffset? ActualEnd { get; set; }
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<ProductionOrderMaterial> Materials { get; init; } = [];
}

public sealed class ProductionOrderMaterial
{
    public Guid Id { get; init; }
    public Guid ProductionOrderId { get; init; }
    public Guid ComponentId { get; init; }
    public Product Component { get; init; } = null!;
    public decimal RequiredQuantity { get; set; }
    public decimal IssuedQuantity { get; set; }
}

public sealed class CapacitySlot
{
    public Guid Id { get; init; }
    public Guid LineId { get; init; }
    public ProductionLine Line { get; init; } = null!;
    public DateOnly SlotDate { get; set; }
    public decimal AvailableHours { get; set; }
    public decimal PlannedHours { get; set; }
    public decimal UsedHours => PlannedHours;
    public decimal RemainingHours => AvailableHours - PlannedHours;
}
