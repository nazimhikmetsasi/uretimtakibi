namespace UretimTakibi.Domain;

public enum PurchaseOrderStatus
{
    Draft = 1,
    Approved = 2,
    PartiallyReceived = 3,
    Completed = 4,
    Cancelled = 5
}

public enum QualityCheckStatus
{
    Accepted = 1,
    Rejected = 2,
    ConditionallyAccepted = 3
}

public enum InvoiceStatus
{
    Draft = 1,
    Approved = 2,
    Cancelled = 3
}

public sealed class PurchaseOrder
{
    public Guid Id { get; init; }
    public required string OrderNo { get; init; }
    public Guid SupplierId { get; set; }
    public Company Supplier { get; init; } = null!;
    public DateTimeOffset OrderDate { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }
    public required string RequestedBy { get; init; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<PurchaseOrderLine> Lines { get; init; } = [];
}

public sealed class PurchaseOrderLine
{
    public Guid Id { get; init; }
    public Guid PurchaseOrderId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public int SortOrder { get; set; }
}

public sealed class GoodsReceipt
{
    public Guid Id { get; init; }
    public required string ReceiptNo { get; init; }
    public Guid? PurchaseOrderId { get; init; }
    public PurchaseOrder? PurchaseOrder { get; init; }
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; init; } = null!;
    public DateTimeOffset ReceiptDate { get; set; }
    public string? DocumentNo { get; set; }
    public QualityCheckStatus QualityStatus { get; set; } = QualityCheckStatus.Accepted;
    public string? QualityNote { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<GoodsReceiptLine> Lines { get; init; } = [];
}

public sealed class GoodsReceiptLine
{
    public Guid Id { get; init; }
    public Guid GoodsReceiptId { get; init; }
    public Guid? PurchaseOrderLineId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class PurchaseInvoice
{
    public Guid Id { get; init; }
    public required string InvoiceNo { get; init; }
    public Guid SupplierId { get; init; }
    public Company Supplier { get; init; } = null!;
    public Guid? PurchaseOrderId { get; init; }
    public Guid? GoodsReceiptId { get; init; }
    public DateTimeOffset InvoiceDate { get; set; }
    public DateTimeOffset DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<PurchaseInvoiceLine> Lines { get; init; } = [];

    public decimal TotalBeforeVat => Lines.Sum(l => l.Quantity * l.UnitPrice);
    public decimal TotalVat => Lines.Sum(l => l.VatAmount);
    public decimal GrandTotal => TotalBeforeVat + TotalVat;
}

public sealed class PurchaseInvoiceLine
{
    public Guid Id { get; init; }
    public Guid PurchaseInvoiceId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }

    public decimal VatAmount => Quantity * UnitPrice * VatRate;
    public decimal LineTotal => Quantity * UnitPrice + VatAmount;
}
