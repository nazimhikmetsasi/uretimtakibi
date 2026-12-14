using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class StockMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<Warehouse>(warehouse =>
        {
            warehouse.ToTable("Warehouses", "erp");
            warehouse.Property(w => w.Code).HasMaxLength(20);
            warehouse.Property(w => w.Name).HasMaxLength(120);
            warehouse.Property(w => w.Location).HasMaxLength(200);
            warehouse.Property(w => w.ResponsiblePerson).HasMaxLength(100);
            warehouse.HasIndex(w => w.Code).IsUnique();
        });

        model.Entity<StockMovement>(movement =>
        {
            movement.ToTable("StockMovements", "erp");
            movement.Property(m => m.DocumentNo).HasMaxLength(30);
            movement.Property(m => m.Quantity).HasPrecision(18, 6);
            movement.Property(m => m.UnitPrice).HasPrecision(18, 4);
            movement.Property(m => m.ReferenceType).HasMaxLength(30);
            movement.Property(m => m.Notes).HasMaxLength(500);
            movement.Property(m => m.CreatedBy).HasMaxLength(100);
            movement.HasIndex(m => new { m.WarehouseId, m.ProductId, m.MovementDate });
            movement.HasOne(m => m.Warehouse).WithMany()
                .HasForeignKey(m => m.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            movement.HasOne(m => m.Product).WithMany()
                .HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<StockBalance>(balance =>
        {
            balance.ToTable("StockBalances", "erp");
            balance.Property(b => b.Quantity).HasPrecision(18, 6);
            balance.Property(b => b.UnitCost).HasPrecision(18, 4);
            balance.HasIndex(b => new { b.WarehouseId, b.ProductId }).IsUnique();
            balance.HasOne(b => b.Warehouse).WithMany()
                .HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            balance.HasOne(b => b.Product).WithMany()
                .HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PendingStockMovement>(pending =>
        {
            pending.ToTable("PendingStockMovements", "erp");
            pending.Property(p => p.Quantity).HasPrecision(18, 6);
            pending.Property(p => p.UnitPrice).HasPrecision(18, 4);
            pending.Property(p => p.ApprovedBy).HasMaxLength(100);
            pending.Property(p => p.RejectionReason).HasMaxLength(500);
            pending.HasIndex(p => p.Status);
            pending.HasOne(p => p.Warehouse).WithMany()
                .HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            pending.HasOne(p => p.Product).WithMany()
                .HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
