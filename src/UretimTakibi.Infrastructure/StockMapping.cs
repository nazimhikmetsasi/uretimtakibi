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
            balance.Property(b => b.ReservedQuantity).HasPrecision(18, 6);
            balance.Property<byte[]>("RowVersion").IsRowVersion();
            balance.Ignore(b => b.AvailableQuantity);
            balance.HasIndex(b => new { b.WarehouseId, b.ProductId }).IsUnique();
            balance.HasOne(b => b.Warehouse).WithMany()
                .HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            balance.HasOne(b => b.Product).WithMany()
                .HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<WorkOrderInventory>(inventory =>
        {
            inventory.ToTable("WorkOrderInventories", "erp");
            inventory.HasKey(item => item.WorkOrderId);
            inventory.Property(item => item.WorkOrderId).ValueGeneratedNever();
            inventory.HasOne<WorkOrder>().WithOne(order => order.Inventory)
                .HasForeignKey<WorkOrderInventory>(item => item.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
            inventory.HasOne(item => item.Warehouse).WithMany().HasForeignKey(item => item.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            inventory.HasOne<BomHeader>().WithMany().HasForeignKey(item => item.BomId).OnDelete(DeleteBehavior.Restrict);
            inventory.Property(item => item.LaborCost).HasPrecision(18, 2);
            inventory.Property(item => item.MaterialCost).HasPrecision(18, 2);
            inventory.Property(item => item.FinishedUnitCost).HasPrecision(18, 4);
        });

        model.Entity<WorkOrderMaterialReservation>(reservation =>
        {
            reservation.ToTable("WorkOrderMaterialReservations", "erp");
            reservation.HasKey(item => new { item.WorkOrderId, item.ProductId });
            reservation.HasOne<WorkOrderInventory>().WithMany(inventory => inventory.Materials)
                .HasForeignKey(item => item.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
            reservation.HasOne(item => item.Product).WithMany().HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            reservation.Property(item => item.QuantityPerUnit).HasPrecision(18, 6);
            reservation.Property(item => item.PlannedQuantity).HasPrecision(18, 6);
            reservation.Property(item => item.PostedQuantity).HasPrecision(18, 6);
            reservation.Property(item => item.UnitCost).HasPrecision(18, 4);
        });

        model.Entity<PendingStockMovement>(pending =>
        {
            pending.ToTable("PendingStockMovements", "erp");
            pending.Property(p => p.Quantity).HasPrecision(18, 6);
            pending.Property(p => p.UnitPrice).HasPrecision(18, 4);
            pending.Property(p => p.ApprovedBy).HasMaxLength(100);
            pending.Property(p => p.RejectionReason).HasMaxLength(500);
            pending.Property(p => p.Status).IsConcurrencyToken();
            pending.HasIndex(p => p.Status);
            pending.HasOne(p => p.Warehouse).WithMany()
                .HasForeignKey(p => p.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            pending.HasOne(p => p.Product).WithMany()
                .HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
