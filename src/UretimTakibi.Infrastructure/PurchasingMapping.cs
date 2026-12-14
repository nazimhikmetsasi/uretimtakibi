using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public static class PurchasingMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("PurchaseOrders", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.OrderNo).HasMaxLength(30);
            e.HasIndex(x => x.OrderNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.RequestedBy).HasMaxLength(100);
            e.Property(x => x.ApprovedBy).HasMaxLength(100);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PurchaseOrderLine>(e =>
        {
            e.ToTable("PurchaseOrderLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 6);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseOrder>().WithMany(o => o.Lines).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<GoodsReceipt>(e =>
        {
            e.ToTable("GoodsReceipts", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceiptNo).HasMaxLength(30);
            e.HasIndex(x => x.ReceiptNo).IsUnique();
            e.Property(x => x.DocumentNo).HasMaxLength(30);
            e.Property(x => x.QualityNote).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.PurchaseOrder).WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<GoodsReceiptLine>(e =>
        {
            e.ToTable("GoodsReceiptLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GoodsReceipt>().WithMany(r => r.Lines).HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => x.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PurchaseInvoice>(e =>
        {
            e.ToTable("PurchaseInvoices", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNo).HasMaxLength(30);
            e.HasIndex(x => x.InvoiceNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.TotalBeforeVat);
            e.Ignore(x => x.TotalVat);
            e.Ignore(x => x.GrandTotal);
        });

        model.Entity<PurchaseInvoiceLine>(e =>
        {
            e.ToTable("PurchaseInvoiceLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseInvoice>().WithMany(i => i.Lines).HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.VatAmount);
            e.Ignore(x => x.LineTotal);
        });
    }
}
