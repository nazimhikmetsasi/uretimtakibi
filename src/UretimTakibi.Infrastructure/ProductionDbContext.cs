using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;
using UretimTakibi.Application;

namespace UretimTakibi.Infrastructure;

public sealed class ProductionDbContext(DbContextOptions<ProductionDbContext> options)
    : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<MaterialLot> MaterialLots => Set<MaterialLot>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<ProductionLine>(line =>
        {
            line.Property(item => item.Code).HasMaxLength(32);
            line.Property(item => item.Name).HasMaxLength(120);
            line.HasIndex(item => item.Code).IsUnique();
        });
        model.Entity<Product>(product =>
        {
            product.Property(item => item.MinimumPurchaseQuantity).HasPrecision(18, 6);
            product.Property(item => item.Code).HasMaxLength(32);
            product.Property(item => item.Name).HasMaxLength(120);
            product.Property(item => item.IdealCycleSeconds).HasPrecision(9, 3);
            product.HasIndex(item => item.Code).IsUnique();
            product.Property(item => item.Weight).HasPrecision(18, 3);
            product.Property(item => item.UnitCost).HasPrecision(18, 4);
            product.Property(item => item.Category).HasMaxLength(ProductService.MaxCategoryLength);
            product.Property(item => item.Barcode).HasMaxLength(ProductService.MaxBarcodeLength);
            product.HasIndex(item => item.Barcode).IsUnique().HasFilter("[Barcode] IS NOT NULL");
        });
        ShiftSchedulingMapping.Map(model);
        ReportingMapping.Map(model);
        model.Entity<ShiftSupervisor>(assignment =>
        {
            assignment.ToTable("ShiftSupervisors");
            assignment.HasKey(item => new { item.ShiftId, item.UserId });
            assignment.Property(item => item.UserId).HasMaxLength(450);
            assignment.HasOne<Shift>().WithMany(item => item.Supervisors)
                .HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<IdentityUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<MaterialLot>(lot =>
        {
            lot.Property(item => item.Code).HasMaxLength(32);
            lot.Property(item => item.BlockedBy).HasMaxLength(450);
            lot.Property(item => item.BlockReason).HasMaxLength(ProductionService.MaxReasonLength);
            lot.HasIndex(item => item.Code).IsUnique();
        });
        model.Entity<WorkOrder>(order =>
        {
            order.ToTable("WorkOrders", table => table.HasCheckConstraint("CK_WorkOrders_TargetQuantity", "[TargetQuantity] > 0"));
            order.Property(item => item.Number).HasMaxLength(32);
            order.Property(item => item.ClosedBy).HasMaxLength(450);
            order.Property(item => item.IdealCycleSeconds).HasPrecision(9, 3);
            order.HasIndex(item => item.SalesOrderLineId).IsUnique();
            order.HasOne<SalesOrderLine>().WithOne().HasForeignKey<WorkOrder>(item => item.SalesOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            order.HasIndex(item => item.Number).IsUnique();
            order.Property(item => item.ExternalOrderNumber).HasMaxLength(ErpOrderIntakeService.ExternalOrderLimit);
            order.HasIndex(item => item.ExternalOrderNumber).IsUnique();
            order.HasIndex(item => item.LineId).IsUnique().HasFilter("[StartedAt] IS NOT NULL AND [ClosedAt] IS NULL");
            order.HasOne(item => item.Line).WithMany().HasForeignKey(item => item.LineId).OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.Product).WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.Shift).WithMany().HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PartLot>(lot =>
        {
            lot.Property(item => item.Id).ValueGeneratedNever();
            lot.Property(item => item.Code).HasMaxLength(48);
            lot.Property(item => item.OpenedBy).HasMaxLength(450);
            lot.ToTable("PartLot", table => table.HasCheckConstraint("CK_PartLot_DirectBlock",
                "([DirectBlockedAt] IS NULL AND [DirectBlockedBy] IS NULL AND [DirectBlockReason] IS NULL) OR "
                + "([DirectBlockedAt] IS NOT NULL AND [DirectBlockedBy] IS NOT NULL AND [DirectBlockReason] IS NOT NULL)"));
            lot.Property(item => item.DirectBlockedBy).HasMaxLength(450);
            lot.Property(item => item.DirectBlockReason).HasMaxLength(ProductionService.MaxReasonLength);
            lot.HasIndex(item => item.Code).IsUnique();
            lot.HasIndex(item => new { item.WorkOrderId, item.Sequence }).IsUnique();
            lot.HasIndex(item => new { item.WorkOrderId, item.OpenRequestId }).IsUnique();
            lot.HasIndex(item => item.WorkOrderId).IsUnique().HasFilter("[ClosedAt] IS NULL");
            lot.HasOne<WorkOrder>().WithMany(item => item.PartLots).HasForeignKey(item => item.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
            lot.HasOne(item => item.MaterialLot).WithMany().HasForeignKey(item => item.MaterialLotId).OnDelete(DeleteBehavior.Restrict);
            lot.HasOne<PartLot>().WithMany().HasForeignKey(item => item.PreviousPartLotId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PartLotReview>(review =>
        {
            review.ToTable("PartLotReviews", table => table.HasCheckConstraint("CK_PartLotReviews_Decision",
                "([Decision] IS NULL AND [DecidedAt] IS NULL AND [DecidedBy] IS NULL AND [DecisionReason] IS NULL) OR "
                + "([Decision] IS NOT NULL AND [Decision] IN (1, 2) AND [DecidedAt] IS NOT NULL AND "
                + "[DecidedBy] IS NOT NULL AND [DecisionReason] IS NOT NULL)"));
            review.HasKey(item => item.PartLotId);
            review.Property(item => item.PartLotId).ValueGeneratedNever();
            review.Property(item => item.DecidedBy).HasMaxLength(450);
            review.Property(item => item.DecisionReason).HasMaxLength(ProductionService.MaxReasonLength);
            review.HasOne(item => item.PartLot).WithOne(item => item.Review)
                .HasForeignKey<PartLotReview>(item => item.PartLotId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProductionReport>(report =>
        {
            report.ToTable("ProductionReports", table => table.HasCheckConstraint("CK_ProductionReports_Quantities",
                "[GoodQuantity] >= 0 AND [ScrapQuantity] >= 0 AND ([GoodQuantity] > 0 OR [ScrapQuantity] > 0)"));
            report.Property(item => item.Id).ValueGeneratedNever();
            report.Property(item => item.RecordedBy).HasMaxLength(450);
            report.Property(item => item.EntryReason).HasMaxLength(ProductionService.MaxReasonLength);
            report.HasIndex(item => new { item.WorkOrderId, item.RequestId }).IsUnique();
            report.HasOne<PartLot>().WithMany(item => item.Reports)
                .HasForeignKey(item => new { item.PartLotId, item.WorkOrderId })
                .HasPrincipalKey(item => new { item.Id, item.WorkOrderId })
                .OnDelete(DeleteBehavior.Restrict);
            report.HasOne(item => item.Shift).WithMany().HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
        CompanyMapping.Map(model);
        ProductMapping.Map(model);
        StockMapping.Map(model);
        PurchasingMapping.Map(model);
        SalesMapping.Map(model);
        MrpMapping.Map(model);
        FinanceMapping.Map(model);
        model.Entity<Product>().Property(p => p.MinStockLevel).HasPrecision(18, 6);
        model.Entity<ErpProductionMessage>(message =>
        {
            message.ToTable("ErpProductionOutbox", table => table.HasCheckConstraint("CK_ErpProductionOutbox_Snapshot",
                "[Version] >= 0 AND [GoodQuantity] >= 0 AND [ScrapQuantity] >= 0 AND ([GoodQuantity] > 0 OR [ScrapQuantity] > 0)"));
            message.HasKey(item => new { item.ReportId, item.Version });
            message.Property(item => item.Version).ValueGeneratedNever();
            message.Property(item => item.LastFailure).HasMaxLength(ErpDispatchService.FailureMessageLimit);
            message.HasIndex(item => new { item.NextAttemptAt, item.QueuedAt }).HasFilter("[SentAt] IS NULL");
            message.Property(item => item.ExternalOrderNumber).HasMaxLength(ErpOrderIntakeService.ExternalOrderLimit);
            message.Property(item => item.PartLotCode).HasMaxLength(48);
            message.Property(item => item.MaterialLotCode).HasMaxLength(32);
            message.Property(item => item.ShiftCode).HasMaxLength(32);
            message.HasOne<ProductionReport>().WithMany(item => item.ErpMessages)
                .HasForeignKey(item => item.ReportId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProductionRevision>(revision =>
        {
            revision.ToTable("ProductionRevisions", table => table.HasCheckConstraint("CK_ProductionRevisions_Quantities",
                "[Good] >= 0 AND [Scrap] >= 0 AND ([Good] > 0 OR [Scrap] > 0) AND [Version] > 0 AND [AdditionalQualityScrap] >= 0"));
            revision.Property(item => item.Id).ValueGeneratedNever();
            revision.Property(item => item.Reason).HasMaxLength(ProductionService.MaxReasonLength);
            revision.Property(item => item.ChangedBy).HasMaxLength(450);
            revision.HasIndex(item => new { item.ReportId, item.Version }).IsUnique();
            revision.HasIndex(item => new { item.ReportId, item.RequestId }).IsUnique();
            revision.HasOne<ProductionReport>().WithMany(item => item.Revisions)
                .HasForeignKey(item => item.ReportId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
