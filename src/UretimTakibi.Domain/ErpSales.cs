namespace UretimTakibi.Domain;

public enum SalesOrderStatus
{
    Quote = 1,
    Confirmed = 2,
    InProduction = 3,
    PartiallyShipped = 4,
    Shipped = 5,
    Invoiced = 6,
    Cancelled = 7
}

public enum ShipmentStatus
{
    Planned = 1,
    Shipped = 2,
    Cancelled = 3
}

public sealed class SalesOrder
{
    public Guid Id { get; init; }
    public required string OrderNo { get; init; }
    public Guid CustomerId { get; set; }
    public Company Customer { get; init; } = null!;
    public DateTimeOffset OrderDate { get; set; }
    public DateTimeOffset? RequestedDeliveryDate { get; set; }
    public SalesOrderStatus Status { get; set; } = SalesOrderStatus.Quote;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<SalesOrderLine> Lines { get; init; } = [];
}

public sealed class SalesOrderLine
{
    public Guid Id { get; init; }
    public Guid SalesOrderId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountRate { get; set; }
    public decimal VatRate { get; set; }
    public decimal ShippedQuantity { get; set; }
    public int SortOrder { get; set; }

    public decimal NetUnitPrice => UnitPrice * (1 - DiscountRate);
    public decimal LineAmount => Quantity * NetUnitPrice;
    public decimal VatAmount => LineAmount * VatRate;
    public decimal LineTotal => LineAmount + VatAmount;
}

public sealed class Shipment
{
    public Guid Id { get; init; }
    public required string ShipmentNo { get; init; }
    public Guid SalesOrderId { get; init; }
    public SalesOrder SalesOrder { get; init; } = null!;
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; init; } = null!;
    public Guid? PlanRequestId { get; init; }
    public DateOnly? PlannedFor { get; init; }
    public DateTimeOffset ShipmentDate { get; set; }
    public string? DispatchedBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancelledBy { get; set; }
    public string? RecipientName { get; set; }
    public string? RecipientAddress { get; set; }
    public string? DispatchWarehouseName { get; set; }
    public string? DispatchWarehouseLocation { get; set; }
    public string? DocumentNo { get; set; }
    public ShipmentStatus Status { get; set; } = ShipmentStatus.Planned;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<ShipmentLine> Lines { get; init; } = [];
}

public sealed class ShipmentLine
{
    public Guid Id { get; init; }
    public Guid ShipmentId { get; init; }
    public Guid SalesOrderLineId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public Guid? PartLotId { get; init; }
    public PartLot? PartLot { get; init; }
    public string? DispatchProductCode { get; set; }
    public string? DispatchProductName { get; set; }
    public ProductUnit? DispatchUnit { get; set; }
}

public sealed class SalesInvoice
{
    public Guid Id { get; init; }
    public required string InvoiceNo { get; init; }
    public Guid CustomerId { get; init; }
    public Company Customer { get; init; } = null!;
    public Guid? SalesOrderId { get; init; }
    public Guid? ShipmentId { get; init; }
    public DateTimeOffset InvoiceDate { get; set; }
    public DateTimeOffset DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<SalesInvoiceLine> Lines { get; init; } = [];

    public decimal TotalBeforeVat => Lines.Sum(l => l.NetAmount);
    public decimal TotalDiscount => Lines.Sum(l => l.DiscountAmount);
    public decimal TotalVat => Lines.Sum(l => l.VatAmount);
    public decimal GrandTotal => TotalBeforeVat + TotalVat;
}

public sealed class SalesInvoiceLine
{
    public Guid Id { get; init; }
    public Guid SalesInvoiceId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountRate { get; set; }
    public decimal VatRate { get; set; }

    public decimal NetUnitPrice => UnitPrice * (1 - DiscountRate);
    public decimal NetAmount => decimal.Round(Quantity * NetUnitPrice, 2, MidpointRounding.AwayFromZero);
    public decimal DiscountAmount => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero) - NetAmount;
    public decimal VatAmount => decimal.Round(NetAmount * VatRate, 2, MidpointRounding.AwayFromZero);
    public decimal LineTotal => NetAmount + VatAmount;
}
