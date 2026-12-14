using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record MrpDemand(Guid ProductId, DateOnly NeededOn, decimal Quantity);
public sealed record MrpStock(Guid ProductId, decimal Quantity);
public sealed record MrpComponent(Guid ParentId, Guid ComponentId, decimal Quantity);
public sealed record MrpInputs(IReadOnlyList<MrpDemand> Demand, IReadOnlyList<Product> Products,
    IReadOnlyList<MrpComponent> Components, IReadOnlyList<MrpStock> Stock);

public sealed record MrpMaterialRequirement(Guid MaterialId, string Code, string Name, ProductUnit Unit, DateOnly NeededOn,
    decimal GrossQuantity, decimal CoveredQuantity, decimal NetQuantity, decimal PurchaseQuantity,
    int? ProcurementLeadDays, DateOnly? OrderBy);
public sealed record MrpMissingBom(string Code, string Name, ProductUnit Unit, DateOnly NeededOn, decimal UncoveredQuantity);
public sealed record MrpResult(DateOnly Today, DateOnly Through, int DemandCount,
    IReadOnlyList<MrpMaterialRequirement> Requirements, IReadOnlyList<MrpMissingBom> MissingBoms);
public sealed record MaterialPlanningSettings(Guid MaterialId, string Code, string Name, ProductUnit Unit,
    decimal? MinimumPurchaseQuantity, int? ProcurementLeadDays);

public interface IMaterialPlanningRepository
{
    Task<MrpInputs> ReadInputsAsync(DateOnly through, DateTimeOffset asOf, CancellationToken token);
    Task<IReadOnlyList<Product>> ListRawMaterialsAsync(CancellationToken token);
    Task<Product?> GetRawMaterialAsync(Guid id, CancellationToken token);
    Task SaveAsync(CancellationToken token);
}

public sealed class MaterialPlanningService(IMaterialPlanningRepository repository, TimeProvider clock)
{
    public async Task<MrpResult> RunAsync(DateOnly? through = null, CancellationToken token = default)
    {
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, ShiftSchedulingService.TimeZone).DateTime);
        var end = through ?? today.AddDays(30);
        var input = await repository.ReadInputsAsync(end, now, token);

        try
        {
            return Calculate(today, end, input, token);
        }
        catch (OverflowException)
        {
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "BOM üzerinden hesaplanan ihtiyaç desteklenen sayı aralığını aşıyor.");
        }
    }

    public async Task<IReadOnlyList<MaterialPlanningSettings>> ListMaterialSettingsAsync(CancellationToken token = default) =>
        (await repository.ListRawMaterialsAsync(token)).Select(product => new MaterialPlanningSettings(
            product.Id, product.Code, product.Name, product.Unit, product.MinimumPurchaseQuantity, product.ProcurementLeadDays)).ToArray();

    public async Task SaveMaterialSettingsAsync(Guid materialId, decimal? minimumPurchaseQuantity, int? procurementLeadDays,
        CancellationToken token = default)
    {
        var material = await repository.GetRawMaterialAsync(materialId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Hammadde bulunamadı.");
        if (minimumPurchaseQuantity is { } minimum
            && (minimum <= 0 || minimum >= 1_000_000_000_000m || minimum != decimal.Round(minimum, 6)
                || (material.Unit == ProductUnit.Piece && minimum != decimal.Truncate(minimum))))
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Asgari alım miktarı pozitif olmalı ve hammadde birimine uymalı.");
        if (procurementLeadDays < 0)
            throw new ProductionRuleException(ProductionError.InvalidTime, "Temin süresi negatif olamaz.");

        material.MinimumPurchaseQuantity = minimumPurchaseQuantity;
        material.ProcurementLeadDays = procurementLeadDays;
        await repository.SaveAsync(token);
    }

    private static MrpResult Calculate(DateOnly today, DateOnly through, MrpInputs input, CancellationToken token)
    {
        var products = input.Products.ToDictionary(product => product.Id);
        var components = input.Components.Where(line => products[line.ParentId].Type != ProductType.RawMaterial)
            .ToLookup(line => line.ParentId);
        var orderedProducts = SortReachableProducts(input.Demand.Select(item => item.ProductId), components, products, token);
        var available = input.Stock.ToDictionary(stock => stock.ProductId, stock => stock.Quantity);
        var requirements = new List<MrpMaterialRequirement>();
        var missingBoms = new List<MrpMissingBom>();

        foreach (var day in input.Demand.GroupBy(item => item.NeededOn).OrderBy(group => group.Key))
        {
            token.ThrowIfCancellationRequested();
            var demand = day.GroupBy(item => item.ProductId)
                .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));
            foreach (var productId in orderedProducts)
            {
                if (!demand.TryGetValue(productId, out var gross) || gross <= 0)
                    continue;

                var product = products[productId];
                var onHand = available.GetValueOrDefault(productId);
                var covered = Math.Min(onHand, gross);
                var net = gross - covered;
                available[productId] = onHand - covered;

                if (product.Type == ProductType.RawMaterial)
                {
                    var requirement = MaterialRequirement(product, day.Key, gross, covered, net);
                    requirements.Add(requirement);
                    available[productId] += requirement.PurchaseQuantity - net;
                }
                else if (net > 0)
                {
                    if (!components.Contains(productId))
                        missingBoms.Add(new(product.Code, product.Name, product.Unit, day.Key, net));
                    foreach (var component in components[productId])
                        demand[component.ComponentId] = demand.GetValueOrDefault(component.ComponentId) + net * component.Quantity;
                }
            }
        }

        return new(today, through, input.Demand.Count,
            requirements.OrderBy(item => item.NeededOn).ThenBy(item => item.Code).ToArray(),
            missingBoms.OrderBy(item => item.NeededOn).ThenBy(item => item.Code).ToArray());
    }

    private static MrpMaterialRequirement MaterialRequirement(Product product, DateOnly neededOn, decimal gross,
        decimal covered, decimal net)
    {
        var purchase = 0m;
        DateOnly? orderBy = null;
        if (net > 0)
        {
            var quantity = Math.Max(net, product.MinimumPurchaseQuantity.GetValueOrDefault());
            purchase = product.Unit == ProductUnit.Piece ? decimal.Ceiling(quantity)
                : decimal.Round(quantity, 6, MidpointRounding.ToPositiveInfinity);
            if (product.ProcurementLeadDays is { } days && days <= neededOn.DayNumber)
                orderBy = neededOn.AddDays(-days);
        }

        return new(product.Id, product.Code, product.Name, product.Unit, neededOn, gross, covered,
            net, purchase, product.ProcurementLeadDays, orderBy);
    }

    private static IReadOnlyList<Guid> SortReachableProducts(IEnumerable<Guid> roots, ILookup<Guid, MrpComponent> components,
        IReadOnlyDictionary<Guid, Product> products, CancellationToken token)
    {
        var reachable = roots.ToHashSet();
        var pending = new Queue<Guid>(reachable);
        var parentCounts = reachable.ToDictionary(id => id, _ => 0);

        // Discover the BOMs reached by demand so unrelated products cannot block the run.
        while (pending.TryDequeue(out var parentId))
        {
            token.ThrowIfCancellationRequested();
            foreach (var line in components[parentId])
            {
                if (reachable.Add(line.ComponentId))
                    pending.Enqueue(line.ComponentId);
                parentCounts[line.ComponentId] = parentCounts.GetValueOrDefault(line.ComponentId) + 1;
            }
        }

        var ready = new Queue<Guid>(parentCounts.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        var result = new List<Guid>(reachable.Count);
        while (ready.TryDequeue(out var id))
        {
            result.Add(id);
            foreach (var line in components[id])
            {
                parentCounts[line.ComponentId]--;
                if (parentCounts[line.ComponentId] == 0)
                    ready.Enqueue(line.ComponentId);
            }
        }

        if (result.Count != reachable.Count)
        {
            var affected = string.Join(", ", parentCounts.Where(pair => pair.Value > 0)
                .Select(pair => products[pair.Key].Code).Order().Take(5));
            throw new ProductionRuleException(ProductionError.Conflict,
                $"Siparişlere bağlı ürün ağaçlarında döngü var. İlgili ürünleri kontrol edin: {affected}.");
        }

        return result;
    }
}
