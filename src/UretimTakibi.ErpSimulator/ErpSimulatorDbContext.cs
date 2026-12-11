using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;

namespace UretimTakibi.ErpSimulator;

internal sealed class ErpSimulatorDbContext(DbContextOptions<ErpSimulatorDbContext> options) : DbContext(options)
{
    public DbSet<ErpReceiptRow> Receipts => Set<ErpReceiptRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ErpReceiptRow>(receipt =>
        {
            receipt.HasKey(item => new { item.ReportId, item.Version });
            receipt.Property(item => item.Version).ValueGeneratedNever();
            receipt.Property(item => item.ExternalOrderNumber).HasMaxLength(ErpOrderIntakeService.ExternalOrderLimit);
            receipt.Property(item => item.PartLotCode).HasMaxLength(48);
            receipt.Property(item => item.MaterialLotCode).HasMaxLength(32);
            receipt.Property(item => item.ShiftCode).HasMaxLength(32);
            receipt.HasIndex(item => item.ExternalOrderNumber);
        });
    }
}

internal sealed class ErpReceiptRow
{
    public Guid ReportId { get; init; }
    public int Version { get; init; }
    public required string ExternalOrderNumber { get; init; }
    public required string PartLotCode { get; init; }
    public required string MaterialLotCode { get; init; }
    public required string ShiftCode { get; init; }
    public DateTimeOffset ProducedAt { get; init; }
    public int GoodQuantity { get; init; }
    public int ScrapQuantity { get; init; }

    public ErpProductionResult Snapshot()
        => new(ReportId, Version, ExternalOrderNumber, PartLotCode, MaterialLotCode, ShiftCode, ProducedAt, GoodQuantity, ScrapQuantity);

    public static ErpReceiptRow From(ErpProductionResult snapshot) => new()
    {
        ReportId = snapshot.ReportId,
        Version = snapshot.Version,
        ExternalOrderNumber = snapshot.ExternalOrderNumber,
        PartLotCode = snapshot.PartLotCode,
        MaterialLotCode = snapshot.MaterialLotCode,
        ShiftCode = snapshot.ShiftCode,
        ProducedAt = snapshot.ProducedAt.ToUniversalTime(),
        GoodQuantity = snapshot.GoodQuantity,
        ScrapQuantity = snapshot.ScrapQuantity
    };
}
