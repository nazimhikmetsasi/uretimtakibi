using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public record SaveProduct(string Code, string Name, ProductType Type, ProductUnit Unit,
    decimal? Weight, string? Category, string? Barcode, decimal IdealCycleSeconds, decimal? UnitCost);
public record ProductSummary(Guid Id, string Code, string Name, ProductType Type, ProductUnit Unit,
    string? Category, decimal? UnitCost, bool HasBom);
public record ProductDetail(Guid Id, string Code, string Name, ProductType Type, ProductUnit Unit,
    decimal? Weight, string? Category, string? Barcode, decimal IdealCycleSeconds, decimal? UnitCost,
    BomHeaderSummary? ActiveBom, IReadOnlyList<BomHeaderSummary> BomHistory);
public record BomHeaderSummary(Guid Id, int Version, DateTimeOffset ValidFrom, DateTimeOffset? ValidTo,
    string CreatedBy, string? Notes, IReadOnlyList<BomLineDetail> Lines);
public record BomLineDetail(Guid Id, Guid ComponentId, string ComponentCode, string ComponentName,
    ProductType ComponentType, decimal Quantity, int SortOrder, string? Notes);
public record BomLineInput(Guid ComponentId, decimal Quantity, int SortOrder, string? Notes);
public record CostBreakdown(string ComponentCode, string ComponentName, decimal Quantity,
    decimal? UnitCost, decimal? LineCost, IReadOnlyList<CostBreakdown> Children);

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token);
    Task<Product?> GetAsync(Guid id, CancellationToken token);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token);
    Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token);
    Task AddAsync(Product product, CancellationToken token);
    Task AddBomAsync(BomHeader bom, CancellationToken token);
    Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token);
    Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token);
    Task SaveAsync(CancellationToken token);
}

public sealed class ProductService(IProductRepository repository, TimeProvider clock)
{
    public const int MaxCodeLength = 32;
    public const int MaxNameLength = 120;
    public const int MaxCategoryLength = 80;
    public const int MaxBarcodeLength = 50;

    public async Task<IReadOnlyList<ProductSummary>> ListAsync(string? search = null, ProductType? typeFilter = null, CancellationToken token = default)
    {
        var products = await repository.ListAsync(search, typeFilter, token);
        var result = new List<ProductSummary>();
        foreach (var p in products)
        {
            var hasBom = await repository.GetActiveBomAsync(p.Id, token) is not null;
            result.Add(new ProductSummary(p.Id, p.Code, p.Name, p.Type, p.Unit, p.Category, p.UnitCost, hasBom));
        }
        return result;
    }

    public async Task<ProductDetail?> GetAsync(Guid id, CancellationToken token = default)
    {
        var p = await repository.GetAsync(id, token);
        if (p is null) return null;
        var activeBom = await repository.GetActiveBomAsync(id, token);
        var history = await repository.GetBomHistoryAsync(id, token);
        return new ProductDetail(p.Id, p.Code, p.Name, p.Type, p.Unit,
            p.Weight, p.Category, p.Barcode, p.IdealCycleSeconds, p.UnitCost,
            activeBom is not null ? MapBom(activeBom) : null,
            history.Select(MapBom).ToArray());
    }

    public async Task<Guid> CreateAsync(SaveProduct input, CancellationToken token = default)
    {
        Validate(input);
        if (await repository.CodeExistsAsync(input.Code.Trim(), null, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' kodu zaten kullanılıyor.");
        if (!string.IsNullOrWhiteSpace(input.Barcode) && await repository.BarcodeExistsAsync(input.Barcode.Trim(), null, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Barcode}' barkodu zaten kullanılıyor.");

        var product = new Product
        {
            Id = Guid.CreateVersion7(),
            Code = input.Code.Trim(),
            Name = input.Name.Trim(),
            IdealCycleSeconds = input.IdealCycleSeconds,
            Type = input.Type,
            Unit = input.Unit,
            Weight = input.Weight,
            Category = input.Category?.Trim(),
            Barcode = input.Barcode?.Trim(),
            UnitCost = input.UnitCost
        };
        await repository.AddAsync(product, token);
        await repository.SaveAsync(token);
        return product.Id;
    }

    public async Task UpdateAsync(Guid id, SaveProduct input, CancellationToken token = default)
    {
        Validate(input);
        var product = await repository.GetAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Ürün bulunamadı.");
        if (await repository.CodeExistsAsync(input.Code.Trim(), id, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' kodu zaten kullanılıyor.");
        if (!string.IsNullOrWhiteSpace(input.Barcode) && await repository.BarcodeExistsAsync(input.Barcode.Trim(), id, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Barcode}' barkodu zaten kullanılıyor.");

        product.Code = input.Code.Trim();
        product.Name = input.Name.Trim();
        product.Type = input.Type;
        product.Unit = input.Unit;
        product.Weight = input.Weight;
        product.Category = input.Category?.Trim();
        product.Barcode = input.Barcode?.Trim();
        product.UnitCost = input.UnitCost;
        await repository.SaveAsync(token);
    }

    public async Task<Guid> CreateBomAsync(Guid productId, IReadOnlyList<BomLineInput> lines, string userId, string? notes = null, CancellationToken token = default)
    {
        if (lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidReason, "BOM en az bir satır içermelidir.");
        foreach (var line in lines)
        {
            if (line.Quantity <= 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
        }

        var product = await repository.GetAsync(productId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Ürün bulunamadı.");
        if (product.Type == ProductType.RawMaterial)
            throw new ProductionRuleException(ProductionError.InvalidReason, "Hammaddeye BOM tanımlanamaz.");

        var componentIds = lines.Select(l => l.ComponentId).Distinct().ToList();
        foreach (var componentId in componentIds)
        {
            var component = await repository.GetAsync(componentId, token)
                ?? throw new ProductionRuleException(ProductionError.NotFound, $"Bileşen bulunamadı: {componentId}");
            if (component.Type == ProductType.Finished)
                throw new ProductionRuleException(ProductionError.InvalidReason, $"Mamul ürün bileşen olamaz: {component.Code}");
        }

        await DetectCycleAsync(productId, componentIds, token);

        var activeBom = await repository.GetActiveBomAsync(productId, token);
        var now = clock.GetUtcNow();
        int nextVersion = (activeBom?.Version ?? 0) + 1;

        if (activeBom is not null)
        {
            activeBom.ValidTo = now;
        }

        var bom = new BomHeader
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            Version = nextVersion,
            ValidFrom = now,
            CreatedAt = now,
            CreatedBy = userId,
            Notes = notes?.Trim()
        };
        foreach (var line in lines)
        {
            bom.Lines.Add(new BomLine
            {
                Id = Guid.CreateVersion7(),
                BomHeaderId = bom.Id,
                ComponentId = line.ComponentId,
                Quantity = line.Quantity,
                SortOrder = line.SortOrder,
                Notes = line.Notes?.Trim()
            });
        }

        await repository.AddBomAsync(bom, token);
        await repository.SaveAsync(token);
        return bom.Id;
    }

    public async Task<CostBreakdown?> CalculateCostAsync(Guid productId, CancellationToken token = default)
    {
        var product = await repository.GetAsync(productId, token);
        if (product is null) return null;
        return await BuildCostTreeAsync(product, 1m, [], token);
    }

    async Task<CostBreakdown> BuildCostTreeAsync(Product product, decimal quantity, HashSet<Guid> visited, CancellationToken token)
    {
        if (product.Type == ProductType.RawMaterial || !visited.Add(product.Id))
        {
            return new CostBreakdown(product.Code, product.Name, quantity,
                product.UnitCost, product.UnitCost * quantity, []);
        }

        var bom = await repository.GetActiveBomAsync(product.Id, token);
        if (bom is null)
        {
            return new CostBreakdown(product.Code, product.Name, quantity,
                product.UnitCost, product.UnitCost * quantity, []);
        }

        var children = new List<CostBreakdown>();
        decimal? totalCost = 0m;
        foreach (var line in bom.Lines.OrderBy(l => l.SortOrder))
        {
            var component = await repository.GetAsync(line.ComponentId, token);
            if (component is null) continue;
            var child = await BuildCostTreeAsync(component, line.Quantity, new HashSet<Guid>(visited), token);
            children.Add(child);
            if (child.LineCost is null) totalCost = null;
            else if (totalCost is not null) totalCost += child.LineCost;
        }

        return new CostBreakdown(product.Code, product.Name, quantity,
            totalCost, totalCost * quantity, children);
    }

    async Task DetectCycleAsync(Guid productId, List<Guid> componentIds, CancellationToken token)
    {
        var visiting = new HashSet<Guid> { productId };
        var complete = new HashSet<Guid>();
        foreach (var componentId in componentIds)
        {
            var stack = new Stack<(Guid Id, bool Expanded)>();
            stack.Push((componentId, false));
            while (stack.TryPop(out var entry))
            {
                if (entry.Expanded)
                {
                    visiting.Remove(entry.Id);
                    complete.Add(entry.Id);
                    continue;
                }

                if (complete.Contains(entry.Id))
                    continue;
                if (!visiting.Add(entry.Id))
                    throw new ProductionRuleException(ProductionError.Conflict, "Döngüsel BOM tespit edildi.");

                stack.Push((entry.Id, true));
                if (await repository.GetActiveBomAsync(entry.Id, token) is { } bom)
                {
                    foreach (var line in bom.Lines)
                        stack.Push((line.ComponentId, false));
                }
            }
        }
    }

    static BomHeaderSummary MapBom(BomHeader bom) => new(
        bom.Id, bom.Version, bom.ValidFrom, bom.ValidTo, bom.CreatedBy, bom.Notes,
        bom.Lines.OrderBy(l => l.SortOrder).Select(l => new BomLineDetail(
            l.Id, l.ComponentId, l.Component.Code, l.Component.Name,
            l.Component.Type, l.Quantity, l.SortOrder, l.Notes)).ToArray());

    static void Validate(SaveProduct input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || input.Code.Trim().Length > MaxCodeLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Ürün kodu 1-{MaxCodeLength} karakter olmalı.");
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > MaxNameLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Ürün adı 1-{MaxNameLength} karakter olmalı.");
        if (!Enum.IsDefined(input.Type))
            throw new ProductionRuleException(ProductionError.InvalidReason, "Geçersiz ürün tipi.");
        if (!Enum.IsDefined(input.Unit))
            throw new ProductionRuleException(ProductionError.InvalidReason, "Geçersiz birim.");
        if (input.Weight is < 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Ağırlık negatif olamaz.");
        if (input.UnitCost is < 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Birim maliyet negatif olamaz.");
        if (!string.IsNullOrWhiteSpace(input.Barcode) && input.Barcode.Trim().Length > MaxBarcodeLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Barkod en fazla {MaxBarcodeLength} karakter olmalı.");
        if (!string.IsNullOrWhiteSpace(input.Category) && input.Category.Trim().Length > MaxCategoryLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Kategori en fazla {MaxCategoryLength} karakter olmalı.");
    }
}
