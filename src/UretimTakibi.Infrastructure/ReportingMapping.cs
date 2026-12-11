using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class ReportingMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<ReportingShift>(shift =>
        {
            shift.ToTable("ReportingShifts");
            shift.HasKey(item => item.ShiftId);
            shift.Property(item => item.ShiftId).ValueGeneratedNever();
            shift.Property(item => item.LineCode).HasMaxLength(32);
            shift.Property(item => item.ShiftCode).HasMaxLength(32);
            shift.Property(item => item.PlannedSeconds).HasPrecision(19, 7);
            shift.Property(item => item.RunSeconds).HasPrecision(19, 7);
            shift.Property(item => item.DowntimeSeconds).HasPrecision(19, 7);
            shift.Property(item => item.Availability).HasPrecision(38, 12);
            shift.Property(item => item.Performance).HasPrecision(38, 12);
            shift.Property(item => item.Quality).HasPrecision(38, 12);
            shift.Property(item => item.PieceQuality).HasPrecision(38, 12);
            shift.Property(item => item.Oee).HasPrecision(38, 12);
        });
        model.Entity<ReportingDowntime>(stop =>
        {
            stop.ToTable("ReportingDowntimes");
            stop.HasKey(item => new { item.ShiftId, item.Cause });
            stop.Property(item => item.Cause).HasConversion<string>().HasMaxLength(32);
            stop.Property(item => item.ShiftSeconds).HasPrecision(19, 7);
            stop.Property(item => item.LostSeconds).HasPrecision(19, 7);
            stop.HasOne<ReportingShift>().WithMany(item => item.Downtimes)
                .HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ReportingLotQuality>(lot =>
        {
            lot.ToTable("ReportingLotQuality");
            lot.HasKey(item => new { item.ShiftId, item.LotCode });
            lot.Property(item => item.LotCode).HasMaxLength(48);
            lot.Property(item => item.OrderNumber).HasMaxLength(32);
            lot.Property(item => item.State).HasConversion<string>().HasMaxLength(32);
            lot.HasOne<ReportingShift>().WithMany(item => item.Lots)
                .HasForeignKey(item => item.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
