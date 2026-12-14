namespace UretimTakibi.Domain;

public sealed class WorkOrderInventory
{
    public Guid WorkOrderId { get; init; }
    public Guid WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public Guid? BomId { get; set; }
    public DateTimeOffset? ReservedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public long PostedProcessed { get; set; }
    public long PostedGood { get; set; }
    public decimal LaborCost { get; set; }
    public decimal MaterialCost { get; set; }
    public decimal? FinishedUnitCost { get; set; }
    public List<WorkOrderMaterialReservation> Materials { get; } = [];
}

public sealed class WorkOrderMaterialReservation
{
    public Guid WorkOrderId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public decimal QuantityPerUnit { get; init; }
    public decimal PlannedQuantity { get; init; }
    public decimal PostedQuantity { get; set; }
    public decimal? UnitCost { get; set; }
}
