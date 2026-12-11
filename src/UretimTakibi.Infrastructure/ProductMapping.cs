using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class ProductMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<BomHeader>(bom =>
        {
            bom.ToTable("BomHeaders", "erp");
            bom.Property(b => b.CreatedBy).HasMaxLength(450);
            bom.Property(b => b.Notes).HasMaxLength(500);
            bom.HasIndex(b => new { b.ProductId, b.Version }).IsUnique();
            bom.HasIndex(b => b.ProductId).IsUnique().HasFilter("[ValidTo] IS NULL");
            bom.HasOne(b => b.Product).WithMany()
                .HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<BomLine>(line =>
        {
            line.ToTable("BomLines", "erp");
            line.Property(l => l.Quantity).HasPrecision(18, 6);
            line.Property(l => l.Notes).HasMaxLength(500);
            line.HasOne<BomHeader>().WithMany(b => b.Lines)
                .HasForeignKey(l => l.BomHeaderId).OnDelete(DeleteBehavior.Cascade);
            line.HasOne(l => l.Component).WithMany()
                .HasForeignKey(l => l.ComponentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
