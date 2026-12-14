using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public static class MrpMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<MrpRun>(e =>
        {
            e.ToTable("MrpRuns", "erp");
            e.HasMany(r => r.Suggestions).WithOne().HasForeignKey(s => s.MrpRunId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<MrpSuggestion>(e =>
        {
            e.ToTable("MrpSuggestions", "erp");
            e.HasOne(s => s.Product).WithMany().HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.Property(s => s.RequiredQuantity).HasPrecision(18, 6);
            e.Property(s => s.CurrentStock).HasPrecision(18, 6);
            e.Property(s => s.NetRequirement).HasPrecision(18, 6);
            e.Property(s => s.SuggestedQuantity).HasPrecision(18, 6);
        });

        model.Entity<ProductionOrder>(e =>
        {
            e.ToTable("ProductionOrders", "erp");
            e.HasOne(o => o.Product).WithMany().HasForeignKey(o => o.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.SalesOrder).WithMany().HasForeignKey(o => o.SalesOrderId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(o => o.BomHeader).WithMany().HasForeignKey(o => o.BomHeaderId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(o => o.Materials).WithOne().HasForeignKey(m => m.ProductionOrderId).OnDelete(DeleteBehavior.Cascade);
            e.Property(o => o.PlannedQuantity).HasPrecision(18, 6);
            e.Property(o => o.CompletedQuantity).HasPrecision(18, 6);
        });

        model.Entity<ProductionOrderMaterial>(e =>
        {
            e.ToTable("ProductionOrderMaterials", "erp");
            e.HasOne(m => m.Component).WithMany().HasForeignKey(m => m.ComponentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(m => m.RequiredQuantity).HasPrecision(18, 6);
            e.Property(m => m.IssuedQuantity).HasPrecision(18, 6);
        });

        model.Entity<CapacitySlot>(e =>
        {
            e.ToTable("CapacitySlots", "erp");
            e.HasOne(s => s.Line).WithMany().HasForeignKey(s => s.LineId).OnDelete(DeleteBehavior.Restrict);
            e.Property(s => s.AvailableHours).HasPrecision(8, 2);
            e.Property(s => s.PlannedHours).HasPrecision(8, 2);
            e.Ignore(s => s.UsedHours);
            e.Ignore(s => s.RemainingHours);
            e.HasIndex(s => new { s.LineId, s.SlotDate }).IsUnique();
        });
    }
}
