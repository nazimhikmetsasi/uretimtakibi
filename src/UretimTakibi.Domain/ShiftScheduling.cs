namespace UretimTakibi.Domain;

public sealed class ShiftTemplate
{
    public Guid Id { get; set; }
    public Guid LineId { get; set; }
    public required string Name { get; set; }
    public TimeOnly StartsAtLocal { get; set; }
    public int DurationMinutes { get; set; }
    public List<ShiftBreak> Breaks { get; } = [];
}

public sealed class ShiftPlan
{
    public Guid Id { get; set; }
    public Guid ShiftId { get; set; }
    public int Version { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public required string ChangedBy { get; set; }
    public string? Reason { get; set; }
    public List<ShiftBreak> Breaks { get; } = [];
}

public sealed class ShiftBreak
{
    public int FromMinute { get; set; }
    public int ToMinute { get; set; }
}

public enum DowntimeCause { Breakdown = 1, Setup, MaterialWait, QualityCheck, Other }

public sealed class LineDowntime
{
    public Guid LineId { get; set; }
    public Guid Id { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public DowntimeCause Cause { get; set; }
    public string? Detail { get; set; }
    public required string RecordedBy { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public string? EntryReason { get; set; }
    public string? EndedBy { get; set; }
}
