namespace UretimTakibi.Domain;

public enum QualityDisposition { Quarantined = 1, Cleared = 2 }

public sealed class PartLotReview
{
    public Guid PartLotId { get; init; }
    public PartLot PartLot { get; init; } = null!;
    public DateTimeOffset QueuedAt { get; init; }
    public QualityDisposition? Decision { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecidedBy { get; set; }
    public string? DecisionReason { get; set; }
}
