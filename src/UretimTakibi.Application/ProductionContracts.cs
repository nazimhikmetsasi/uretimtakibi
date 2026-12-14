using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public enum ProductionError { NotFound, Conflict, InvalidQuantity, BlockedMaterial, Closed, Forbidden, InvalidTime, InvalidReason, InvalidDecision, BlockedPartLot, InvalidInput }

public sealed class ProductionRuleException(ProductionError error, string message) : Exception(message)
{
    public ProductionError Error { get; } = error;
}

public sealed record SelectMaterial(Guid OrderId, Guid MaterialId, Guid? ExpectedPartLotId, Guid RequestId, string Actor);
public sealed record RecordProduction(Guid OrderId, Guid PartLotId, Guid RequestId, int Good, int Scrap, string Actor)
{
    public Guid? ExpectedShiftId { get; init; }
}

public sealed record OrderSummary(Guid Id, string Number, string Product, string Line, string Shift, int Target, DateTimeOffset? ClosedAt = null, string? ClosedBy = null);
public sealed record MaterialOption(Guid Id, string Code);
public sealed record RevisionDetails(int Version, int PreviousGood, int PreviousScrap, int Good, int Scrap, string Reason, string ChangedBy, DateTimeOffset ChangedAt, int AdditionalQualityScrap = 0);

public sealed record ErpDeliveryDetails(int Version, DateTimeOffset QueuedAt, DateTimeOffset? SentAt, string? LastFailure);

public sealed record ReportDetails(Guid Id, int Good, int Scrap, DateTimeOffset ProducedAt, DateTimeOffset RecordedAt, string RecordedBy)
{
    public Guid ShiftId { get; init; }
    public string ShiftCode { get; init; } = "";
    public int Version { get; init; }
    public int ReportedGood { get; init; }
    public int ReportedScrap { get; init; }
    public int QualityScrap { get; init; }
    public string? EntryReason { get; init; }
    public ErpDeliveryDetails? ErpDelivery { get; init; }
    public IReadOnlyList<RevisionDetails> Revisions { get; init; } = [];
}
public sealed record LotDetails(Guid Id, string Code, string MaterialCode, DateTimeOffset? ClosedAt, long Good, long Scrap, IReadOnlyList<ReportDetails> Reports, LotQualityDetails? Quality = null, PartLotBlockDetails? DirectBlock = null, bool IsQuarantined = false);
public sealed record OrderDetails(OrderSummary Order, IReadOnlyList<LotDetails> Lots, IReadOnlyList<MaterialOption> Materials,
    LotDetails? ActiveLot, long Good, long Scrap, bool TargetReached)
{
    public int ActivityVersion { get; init; }
    public bool CanReportProduction { get; init; }
    public Guid? ActiveShiftId { get; init; }
    public string? ActiveShiftCode { get; init; }
    public bool CanClose { get; init; }
    public ProductionInventoryDetails Inventory { get; init; } = ProductionInventoryDetails.Empty;
    public IReadOnlySet<Guid> EditableReports { get; init; } = new HashSet<Guid>();
    public IReadOnlySet<Guid> LotsAcceptingMissingReports { get; init; } = new HashSet<Guid>();
}
public sealed record TraceDetails(OrderSummary Order, LotDetails Lot);

public interface IProductionRepository
{
    Task<IReadOnlyList<WorkOrder>> ListAsync(CancellationToken cancellationToken);
    Task<WorkOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<WorkOrder?> FindOrderByLotAsync(string lotCode, CancellationToken cancellationToken);
    Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken cancellationToken);
    Task<MaterialLot?> GetMaterialAsync(Guid materialId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, long>> GetShippedLotQuantitiesAsync(Guid orderId, CancellationToken token);
    Task<PartLotReview?> GetReviewAsync(Guid partLotId, CancellationToken cancellationToken);
    Task<Shift?> FindPlannedShiftAsync(Guid lineId, DateTimeOffset producedAt, CancellationToken cancellationToken);
    Task<bool> HasPlannedShiftsAsync(Guid lineId, CancellationToken cancellationToken);
    Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken cancellationToken);
    Task<TResult> ChangeAsync<TResult>(Guid orderId, Func<WorkOrder, CancellationToken, Task<TResult>> change, CancellationToken cancellationToken);
}
