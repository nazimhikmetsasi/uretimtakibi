using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public static class SalesMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<SalesOrder>(e =>
        {
            e.ToTable("SalesOrders", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.OrderNo).HasMaxLength(30);
            e.HasIndex(x => x.OrderNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.Property(x => x.ApprovedBy).HasMaxLength(100);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<SalesOrderLine>(e =>
        {
            e.ToTable("SalesOrderLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.DiscountRate).HasPrecision(5, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.Property(x => x.ShippedQuantity).HasPrecision(18, 6);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SalesOrder>().WithMany(o => o.Lines).HasForeignKey(x => x.SalesOrderId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.NetUnitPrice);
            e.Ignore(x => x.LineAmount);
            e.Ignore(x => x.VatAmount);
            e.Ignore(x => x.LineTotal);
        });

        model.Entity<Shipment>(e =>
        {
            e.ToTable("Shipments", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ShipmentNo).HasMaxLength(30);
            e.HasIndex(x => x.ShipmentNo).IsUnique();
            e.HasIndex(x => x.PlanRequestId).IsUnique();
            e.Property(x => x.DispatchedBy).HasMaxLength(100);
            e.Property(x => x.CancelledBy).HasMaxLength(100);
            e.Property(x => x.RecipientName).HasMaxLength(CompanyService.MaxTitleLength);
            e.Property(x => x.RecipientAddress).HasMaxLength(582);
            e.Property(x => x.DispatchWarehouseName).HasMaxLength(120);
            e.Property(x => x.DispatchWarehouseLocation).HasMaxLength(200);
            e.Property(x => x.DocumentNo).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.SalesOrder).WithMany().HasForeignKey(x => x.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<ShipmentLine>(e =>
        {
            e.ToTable("ShipmentLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.DispatchProductCode).HasMaxLength(32);
            e.Property(x => x.DispatchProductName).HasMaxLength(120);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PartLot).WithMany().HasForeignKey(x => x.PartLotId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Shipment>().WithMany(s => s.Lines).HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<SalesOrderLine>().WithMany().HasForeignKey(x => x.SalesOrderLineId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<SalesInvoice>(e =>
        {
            e.ToTable("SalesInvoices", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.InvoiceNo).HasMaxLength(30);
            e.HasIndex(x => x.InvoiceNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Shipment>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.TotalBeforeVat);
            e.Ignore(x => x.TotalDiscount);
            e.Ignore(x => x.TotalVat);
            e.Ignore(x => x.GrandTotal);
        });

        model.Entity<SalesInvoiceLine>(e =>
        {
            e.ToTable("SalesInvoiceLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.DiscountRate).HasPrecision(5, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SalesInvoice>().WithMany(i => i.Lines).HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.NetUnitPrice);
            e.Ignore(x => x.NetAmount);
            e.Ignore(x => x.DiscountAmount);
            e.Ignore(x => x.VatAmount);
            e.Ignore(x => x.LineTotal);
        });
    }
}
