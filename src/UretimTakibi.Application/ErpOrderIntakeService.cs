using System.Text.RegularExpressions;
using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public enum ErpIntakeStatus { Created, Replayed, Invalid, UnavailableRouting, Conflict }
public sealed record ErpWorkOrder(string? ExternalOrderNumber, string? LineCode, string? ProductCode,
    string? ShiftCode, int TargetQuantity);
public sealed record ErpWorkOrderReceipt(Guid Id, string Number, string ExternalOrderNumber, string LineCode,
    string ProductCode, string ShiftCode, int TargetQuantity, decimal IdealCycleSeconds);
public sealed record ErpIntakeResult(ErpIntakeStatus Status, ErpWorkOrderReceipt? Order = null, string? Message = null);
public sealed record ErpRouting(ProductionLine Line, Product Product, Shift Shift);

public interface IErpOrderRepository
{
    Task<ErpIntakeResult> ReceiveAsync(string number, string lineCode,
        Func<WorkOrder?, Guid?, CancellationToken, Task<ErpIntakeResult>> receive, CancellationToken token);
    Task<ErpRouting?> FindRoutingAsync(Guid lineId, string productCode, string shiftCode, CancellationToken token);
    void Add(WorkOrder order);
}

public sealed partial class ErpOrderIntakeService(IErpOrderRepository repository)
{
    private const string OrderPrefix = "ERP-";
    private const int CodeLimit = 32;
    public const int ExternalOrderLimit = CodeLimit - 4;

    public Task<ErpIntakeResult> ReceiveAsync(ErpWorkOrder request, CancellationToken token = default)
    {
        var external = Normalize(request.ExternalOrderNumber, ExternalOrderLimit);
        var line = Normalize(request.LineCode, CodeLimit);
        var product = Normalize(request.ProductCode, CodeLimit);
        var shift = Normalize(request.ShiftCode, CodeLimit);
        if (external is null || line is null || product is null || shift is null || request.TargetQuantity <= 0)
            return Task.FromResult(new ErpIntakeResult(ErpIntakeStatus.Invalid,
                Message: "Emir numarası ve hat, ürün, vardiya kodları geçerli olmalı. Hedef adet sıfırdan büyük olmalı."));

        var number = OrderPrefix + external;
        return repository.ReceiveAsync(number, line, async (existing, lineId, ct) =>
        {
            if (existing is not null)
            {
                if (existing.ExternalOrderNumber != external || !SameCode(existing.Line.Code, line)
                    || !SameCode(existing.Product.Code, product) || !SameCode(existing.Shift.Code, shift)
                    || existing.TargetQuantity != request.TargetQuantity)
                    return new(ErpIntakeStatus.Conflict, Message: "Bu dış emir numarası farklı bilgilerle kayıtlı.");

                return new(ErpIntakeStatus.Replayed, Receipt(existing));
            }

            var route = lineId is { } id ? await repository.FindRoutingAsync(id, product, shift, ct) : null;
            if (route is null || route.Shift.ClosedAt is not null || route.Product.IdealCycleSeconds <= 0)
                return new(ErpIntakeStatus.UnavailableRouting,
                    Message: "Üretim hattı, ürün ve açık vardiyayı kontrol et. Üründe pozitif ideal çevrim süresi tanımlanmalı.");

            var order = new WorkOrder
            {
                Id = Guid.NewGuid(),
                Number = number,
                ExternalOrderNumber = external,
                LineId = route.Line.Id,
                Line = route.Line,
                ProductId = route.Product.Id,
                Product = route.Product,
                ShiftId = route.Shift.Id,
                Shift = route.Shift,
                TargetQuantity = request.TargetQuantity,
                IdealCycleSeconds = route.Product.IdealCycleSeconds
            };
            repository.Add(order);
            return new(ErpIntakeStatus.Created, Receipt(order));
        }, token);
    }

    private static ErpWorkOrderReceipt Receipt(WorkOrder order)
        => new(order.Id, order.Number, order.ExternalOrderNumber!, order.Line.Code, order.Product.Code,
            order.Shift.Code, order.TargetQuantity, order.IdealCycleSeconds);

    private static bool SameCode(string stored, string incoming) => string.Equals(stored, incoming, StringComparison.OrdinalIgnoreCase);

    private static string? Normalize(string? raw, int max)
    {
        var code = raw?.Trim();
        return code is not null && code.Length <= max && ValidCode().IsMatch(code) ? code.ToUpperInvariant() : null;
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ValidCode();
}
