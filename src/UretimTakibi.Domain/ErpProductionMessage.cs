namespace UretimTakibi.Domain;

public sealed class ErpProductionMessage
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
    public DateTimeOffset QueuedAt { get; init; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public Guid? LeaseId { get; set; }
    public int FailedAttempts { get; set; }
    public string? LastFailure { get; set; }
}
