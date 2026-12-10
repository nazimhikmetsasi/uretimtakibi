using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class ShiftSchedulingMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<Shift>(shift =>
        {
            shift.Property(item => item.Code).HasMaxLength(32);
            shift.HasOne<ProductionLine>().WithMany().HasForeignKey(item => item.LineId).OnDelete(DeleteBehavior.Restrict);
            shift.HasOne<ShiftTemplate>().WithMany().HasForeignKey(item => item.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ShiftTemplate>(template =>
        {
            template.ToTable("ShiftTemplates", table => table.HasCheckConstraint("CK_ShiftTemplates_Duration",
                "[DurationMinutes] > 0 AND [DurationMinutes] <= 1440"));
            template.Property(item => item.Id).ValueGeneratedNever();
            template.Property(item => item.Name).HasMaxLength(ShiftSchedulingService.MaximumTemplateNameLength);
            template.HasOne<ProductionLine>().WithMany().HasForeignKey(item => item.LineId).OnDelete(DeleteBehavior.Restrict);
            template.OwnsMany(item => item.Breaks, breaks => MapBreaks(breaks, "ShiftTemplateBreaks", "ShiftTemplateId"));
        });
        model.Entity<ShiftPlan>(plan =>
        {
            plan.ToTable("ShiftPlans", table => table.HasCheckConstraint("CK_ShiftPlans_Window", "[EndsAt] > [StartsAt] AND [Version] > 0"));
            plan.Property(item => item.Id).ValueGeneratedNever();
            plan.Property(item => item.ChangedBy).HasMaxLength(450);
            plan.Property(item => item.Reason).HasMaxLength(ProductionService.MaxReasonLength);
            plan.HasIndex(item => new { item.ShiftId, item.Version }).IsUnique();
            plan.HasOne<Shift>().WithMany(item => item.Plans).HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
            plan.OwnsMany(item => item.Breaks, breaks => MapBreaks(breaks, "ShiftPlanBreaks", "ShiftPlanId"));
        });
        model.Entity<LineDowntime>(downtime =>
        {
            downtime.ToTable("LineDowntimes", table => table.HasCheckConstraint("CK_LineDowntimes_Window",
                "([EndedAt] IS NULL AND [EndedBy] IS NULL AND [EntryReason] IS NULL) OR " +
                "([EndedAt] IS NOT NULL AND [EndedAt] > [StartedAt] AND [EndedBy] IS NOT NULL)"));
            downtime.HasKey(item => new { item.LineId, item.Id });
            downtime.Property(item => item.Detail).HasMaxLength(ProductionService.MaxReasonLength);
            downtime.Property(item => item.EntryReason).HasMaxLength(ProductionService.MaxReasonLength);
            downtime.Property(item => item.RecordedBy).HasMaxLength(450);
            downtime.Property(item => item.EndedBy).HasMaxLength(450);
            downtime.HasIndex(item => new { item.LineId, item.StartedAt });
            downtime.HasIndex(item => item.LineId).IsUnique().HasFilter("[EndedAt] IS NULL");
            downtime.HasOne<ProductionLine>().WithMany().HasForeignKey(item => item.LineId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void MapBreaks<TOwner>(OwnedNavigationBuilder<TOwner, ShiftBreak> breaks, string tableName, string ownerKey)
        where TOwner : class
    {
        breaks.ToTable(tableName, table => table.HasCheckConstraint($"CK_{tableName}_Window",
            "[FromMinute] >= 0 AND [ToMinute] > [FromMinute] AND [ToMinute] <= 1440"));
        breaks.WithOwner().HasForeignKey(ownerKey);
        breaks.HasKey(ownerKey, nameof(ShiftBreak.FromMinute));
        breaks.Property(item => item.FromMinute).ValueGeneratedNever();
    }
}
