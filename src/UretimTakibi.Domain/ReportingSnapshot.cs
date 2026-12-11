namespace UretimTakibi.Domain;

public enum LotQualityState { NoReview, Pending, Released, Quarantined }

public sealed class ReportingShift
{
    public Guid ShiftId { get; init; }
    public Guid LineId { get; init; }
    public required string LineCode { get; init; }
    public required string ShiftCode { get; init; }
    public DateOnly ShiftDate { get; init; }
    public int PlanVersion { get; init; }
    public DateTimeOffset StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public DateTimeOffset CalculatedAt { get; init; }
    public DateTimeOffset RefreshStartedAt { get; init; }
    public decimal PlannedSeconds { get; init; }
    public decimal RunSeconds { get; init; }
    public decimal DowntimeSeconds { get; init; }
    public long GoodQuantity { get; init; }
    public long ScrapQuantity { get; init; }
    public decimal? Availability { get; init; }
    public decimal? Performance { get; init; }
    public decimal? Quality { get; init; }
    public decimal? PieceQuality { get; init; }
    public decimal? Oee { get; init; }
    public bool HasIssues { get; init; }
    public List<ReportingDowntime> Downtimes { get; } = [];
    public List<ReportingLotQuality> Lots { get; } = [];
}

public sealed class ReportingDowntime
{
    public Guid ShiftId { get; init; }
    public DowntimeCause Cause { get; init; }
    public int StopCount { get; init; }
    public decimal ShiftSeconds { get; init; }
    public decimal LostSeconds { get; init; }
}

public sealed class ReportingLotQuality
{
    public Guid ShiftId { get; init; }
    public required string LotCode { get; init; }
    public required string OrderNumber { get; init; }
    public LotQualityState State { get; init; }
    public long GoodQuantity { get; init; }
    public long ScrapQuantity { get; init; }
}
