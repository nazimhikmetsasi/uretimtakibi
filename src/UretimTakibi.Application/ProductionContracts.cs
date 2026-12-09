using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public enum ProductionError { NotFound, Conflict, InvalidQuantity, BlockedMaterial, Closed }

public sealed class ProductionRuleException(ProductionError error, string message) : Exception(message)
{
    public ProductionError Error { get; } = error;
}

public sealed record SelectMaterial(Guid OrderId, Guid MaterialId, Guid? ExpectedPartLotId, Guid RequestId, string Actor);
public sealed record RecordProduction(Guid OrderId, Guid PartLotId, Guid RequestId, int Good, int Scrap, string Actor);

public sealed record OrderSummary(Guid Id, string Number, string Product, string Line, string Shift, int Target);
public sealed record MaterialOption(Guid Id, string Code);
public sealed record ReportDetails(Guid Id, int Good, int Scrap, DateTimeOffset ProducedAt, DateTimeOffset RecordedAt, string RecordedBy);
public sealed record LotDetails(Guid Id, string Code, string MaterialCode, DateTimeOffset? ClosedAt, long Good, long Scrap, IReadOnlyList<ReportDetails> Reports);
public sealed record OrderDetails(OrderSummary Order, IReadOnlyList<LotDetails> Lots, IReadOnlyList<MaterialOption> Materials,
    LotDetails? ActiveLot, long Good, long Scrap, bool TargetReached);
public sealed record TraceDetails(OrderSummary Order, LotDetails Lot);

public interface IProductionRepository
{
    Task<IReadOnlyList<WorkOrder>> ListAsync(CancellationToken cancellationToken);
    Task<WorkOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<WorkOrder?> FindOrderByLotAsync(string lotCode, CancellationToken cancellationToken);
    Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken cancellationToken);
    Task<MaterialLot?> GetMaterialAsync(Guid materialId, CancellationToken cancellationToken);
    Task<TResult> ChangeAsync<TResult>(Guid orderId, Func<WorkOrder, CancellationToken, Task<TResult>> change, CancellationToken cancellationToken);
}
