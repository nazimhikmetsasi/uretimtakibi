# Paket 6.2 — Ürün Kartı Genişletme ve BOM Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extend the Product entity with ERP fields (type, unit, weight, category, barcode, unit cost) and add Bill of Materials (BOM) with versioning, nested BOM support, cycle detection, and cost calculation.

**Architecture:** Existing Product entity in `ProductionModel.cs` gets new properties. New BomHeader/BomLine entities live in `erp.` DB schema. ProductService + IProductRepository follow the CompanyService pattern. ProductsController + 3 Razor views follow CompaniesController pattern.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core + SQL Server, Razor + Tailwind CSS, xUnit v3

## Global Constraints

- All new ERP tables use `erp.` schema
- Product extensions go on the existing Products table (default schema)
- Migration must set `Type=Finished`, `Unit=Piece` for existing rows
- Follow existing patterns: CompanyService/SqlCompanyRepository/CompanyMapping/CompaniesController
- Error handling uses `ProductionRuleException` with `ProductionError` enum
- Turkish UI text, Turkish route segments (`/urunler`, `/yeni`, `/duzenle`)
- Tailwind CSS with existing design tokens (primary #1E3A5F, accent #F59E0B, etc.)
- xUnit v3 with in-memory repository pattern (no DB in unit tests)
- User commits and pushes manually — give `git add` + `git commit` commands

---

### Task 1: Domain — Product entity extension and BOM entities

**Files:**
- Modify: `src/UretimTakibi.Domain/ProductionModel.cs` (add enums, extend Product class, add BomHeader/BomLine)

**Interfaces:**
- Produces:
  - `enum ProductType { RawMaterial = 1, SemiFinished = 2, Finished = 3 }`
  - `enum ProductUnit { Piece = 1, Kg = 2, Meter = 3 }`
  - `Product.Type`, `Product.Unit`, `Product.Weight`, `Product.Category`, `Product.Barcode`, `Product.UnitCost`
  - `class BomHeader { Id, ProductId, Product, Version, ValidFrom, ValidTo, CreatedAt, CreatedBy, Notes, Lines }`
  - `class BomLine { Id, BomHeaderId, ComponentId, Component, Quantity, SortOrder, Notes }`

- [ ] **Step 1: Add enums and extend Product**

Add before the `Product` class in `src/UretimTakibi.Domain/ProductionModel.cs`:

```csharp
public enum ProductType { RawMaterial = 1, SemiFinished = 2, Finished = 3 }
public enum ProductUnit { Piece = 1, Kg = 2, Meter = 3 }
```

Modify the `Product` class — change `Code` and `Name` from `init` to `set` (needed for update), add new properties:

```csharp
public sealed class Product
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public decimal IdealCycleSeconds { get; init; }
    public ProductType Type { get; set; } = ProductType.Finished;
    public ProductUnit Unit { get; set; } = ProductUnit.Piece;
    public decimal? Weight { get; set; }
    public string? Category { get; set; }
    public string? Barcode { get; set; }
    public decimal? UnitCost { get; set; }
}
```

- [ ] **Step 2: Add BomHeader and BomLine classes**

Add at the end of `src/UretimTakibi.Domain/ProductionModel.cs`:

```csharp
public sealed class BomHeader
{
    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; set; } = null!;
    public int Version { get; init; }
    public DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset? ValidTo { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public required string CreatedBy { get; init; }
    public string? Notes { get; set; }
    public List<BomLine> Lines { get; init; } = [];
}

public sealed class BomLine
{
    public Guid Id { get; init; }
    public Guid BomHeaderId { get; init; }
    public Guid ComponentId { get; init; }
    public Product Component { get; set; } = null!;
    public decimal Quantity { get; init; }
    public int SortOrder { get; init; }
    public string? Notes { get; set; }
}
```

- [ ] **Step 3: Verify build**

Run: `dotnet build src/UretimTakibi.Domain --no-restore -c Release`
Expected: 0 errors (warnings may exist from other projects)

---

### Task 2: Application — ProductService, DTOs, IProductRepository

**Files:**
- Create: `src/UretimTakibi.Application/ProductService.cs`

**Interfaces:**
- Consumes: `Product`, `BomHeader`, `BomLine`, `ProductType`, `ProductUnit` from Task 1; `ProductionRuleException`, `ProductionError` from `ProductionContracts.cs`
- Produces:
  - `IProductRepository` interface (10 methods)
  - `ProductService` class with `ListAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `CreateBomAsync`, `CalculateCostAsync`
  - DTOs: `SaveProduct`, `ProductSummary`, `ProductDetail`, `BomLineInput`, `BomHeaderSummary`, `BomLineDetail`, `CostBreakdown`

- [ ] **Step 1: Create ProductService.cs with DTOs and interface**

Create `src/UretimTakibi.Application/ProductService.cs`:

```csharp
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
        var visited = new HashSet<Guid> { productId };
        var queue = new Queue<Guid>(componentIds);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!visited.Add(id))
                throw new ProductionRuleException(ProductionError.Conflict, "Döngüsel BOM tespit edildi.");
            var bom = await repository.GetActiveBomAsync(id, token);
            if (bom is null) continue;
            foreach (var line in bom.Lines)
                queue.Enqueue(line.ComponentId);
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
```

- [ ] **Step 2: Verify build**

Run: `dotnet build src/UretimTakibi.Application --no-restore -c Release`
Expected: 0 errors

---

### Task 3: Tests — ProductServiceTests with in-memory repository

**Files:**
- Create: `tests/UretimTakibi.Tests/ProductServiceTests.cs`

**Interfaces:**
- Consumes: All types from Task 1 and Task 2

- [ ] **Step 1: Create test file with in-memory repository and all 11 tests**

Create `tests/UretimTakibi.Tests/ProductServiceTests.cs`:

```csharp
using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ProductServiceTests
{
    private readonly InMemoryProductRepository _repo = new();
    private readonly ProductService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ProductServiceTests() => _service = new ProductService(_repo, TimeProvider.System);

    [Fact]
    public async Task CreateAndGet()
    {
        var id = await _service.CreateAsync(new SaveProduct("P-100", "Test Mamul", ProductType.Finished,
            ProductUnit.Piece, 1.5m, "Metal", "8690000000001", 2m, 10m), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.NotNull(detail);
        Assert.Equal("P-100", detail.Code);
        Assert.Equal("Test Mamul", detail.Name);
        Assert.Equal(ProductType.Finished, detail.Type);
        Assert.Equal(ProductUnit.Piece, detail.Unit);
        Assert.Equal(1.5m, detail.Weight);
        Assert.Equal("Metal", detail.Category);
        Assert.Equal("8690000000001", detail.Barcode);
        Assert.Equal(10m, detail.UnitCost);
    }

    [Fact]
    public async Task DuplicateCodeThrows()
    {
        await _service.CreateAsync(new SaveProduct("DUP", "Ürün 1", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("DUP", "Ürün 2", ProductType.RawMaterial,
                ProductUnit.Kg, null, null, null, 0m, 3m), Token));
        Assert.Contains("DUP", ex.Message);
    }

    [Fact]
    public async Task DuplicateBarcodeThrows()
    {
        await _service.CreateAsync(new SaveProduct("BC-1", "Ürün A", ProductType.Finished,
            ProductUnit.Piece, null, null, "BARCODE1", 2m, null), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("BC-2", "Ürün B", ProductType.Finished,
                ProductUnit.Piece, null, null, "BARCODE1", 2m, null), Token));
        Assert.Contains("BARCODE1", ex.Message);
    }

    [Fact]
    public async Task UpdateChangesFields()
    {
        var id = await _service.CreateAsync(new SaveProduct("UPD", "Eski", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);
        await _service.UpdateAsync(id, new SaveProduct("UPD", "Yeni", ProductType.SemiFinished,
            ProductUnit.Kg, 2.5m, "Plastik", "9900001", 3m, 15m), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.Equal("Yeni", detail!.Name);
        Assert.Equal(ProductType.SemiFinished, detail.Type);
        Assert.Equal(ProductUnit.Kg, detail.Unit);
        Assert.Equal(2.5m, detail.Weight);
        Assert.Equal(15m, detail.UnitCost);
    }

    [Fact]
    public async Task CreateBomWithTwoComponents()
    {
        var rawA = await _service.CreateAsync(new SaveProduct("HAM-A", "Sac A", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var rawB = await _service.CreateAsync(new SaveProduct("HAM-B", "Sac B", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 8m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("MAM-1", "Mamul 1", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        var bomId = await _service.CreateBomAsync(finished,
            [new BomLineInput(rawA, 2m, 1, null), new BomLineInput(rawB, 1.5m, 2, null)],
            "vardiya", null, Token);

        var detail = await _service.GetAsync(finished, Token);
        Assert.NotNull(detail!.ActiveBom);
        Assert.Equal(1, detail.ActiveBom.Version);
        Assert.Equal(2, detail.ActiveBom.Lines.Count);
    }

    [Fact]
    public async Task BomVersioningClosesOldVersion()
    {
        var raw = await _service.CreateAsync(new SaveProduct("HAM-V", "Hammadde", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 10m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("MAM-V", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(finished, [new BomLineInput(raw, 1m, 1, null)], "user1", null, Token);
        await _service.CreateBomAsync(finished, [new BomLineInput(raw, 2m, 1, null)], "user2", "v2", Token);

        var detail = await _service.GetAsync(finished, Token);
        Assert.NotNull(detail!.ActiveBom);
        Assert.Equal(2, detail.ActiveBom.Version);
        Assert.Equal(2, detail.BomHistory.Count);
        Assert.NotNull(detail.BomHistory.First(h => h.Version == 1).ValidTo);
    }

    [Fact]
    public async Task RawMaterialCannotHaveBom()
    {
        var raw = await _service.CreateAsync(new SaveProduct("HAM-X", "Hammadde X", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var raw2 = await _service.CreateAsync(new SaveProduct("HAM-Y", "Hammadde Y", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 3m), Token);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateBomAsync(raw, [new BomLineInput(raw2, 1m, 1, null)], "user", null, Token));
        Assert.Contains("Hammadde", ex.Message);
    }

    [Fact]
    public async Task CyclicBomThrows()
    {
        var a = await _service.CreateAsync(new SaveProduct("SEMI-A", "Yarı A", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);
        var b = await _service.CreateAsync(new SaveProduct("SEMI-B", "Yarı B", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);

        await _service.CreateBomAsync(a, [new BomLineInput(b, 1m, 1, null)], "user", null, Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateBomAsync(b, [new BomLineInput(a, 1m, 1, null)], "user", null, Token));
        Assert.Contains("Döngüsel", ex.Message);
    }

    [Fact]
    public async Task CostCalculationSingleLevel()
    {
        var rawA = await _service.CreateAsync(new SaveProduct("C-HAM-A", "Ham A", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var rawB = await _service.CreateAsync(new SaveProduct("C-HAM-B", "Ham B", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 8m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("C-MAM", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(finished,
            [new BomLineInput(rawA, 2m, 1, null), new BomLineInput(rawB, 1.5m, 2, null)],
            "user", null, Token);

        var cost = await _service.CalculateCostAsync(finished, Token);
        Assert.NotNull(cost);
        // 5*2 + 8*1.5 = 10 + 12 = 22
        Assert.Equal(22m, cost.LineCost);
        Assert.Equal(2, cost.Children.Count);
    }

    [Fact]
    public async Task CostCalculationNestedBom()
    {
        var rawX = await _service.CreateAsync(new SaveProduct("N-HAM", "Hammadde", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 4m), Token);
        var semi = await _service.CreateAsync(new SaveProduct("N-SEMI", "Yarı Mamul", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);
        var finished = await _service.CreateAsync(new SaveProduct("N-MAM", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(semi, [new BomLineInput(rawX, 3m, 1, null)], "user", null, Token);
        // semi cost = 4 * 3 = 12
        await _service.CreateBomAsync(finished, [new BomLineInput(semi, 2m, 1, null)], "user", null, Token);
        // finished cost = 12 * 2 = 24

        var cost = await _service.CalculateCostAsync(finished, Token);
        Assert.NotNull(cost);
        Assert.Equal(24m, cost.LineCost);
        Assert.Single(cost.Children);
        Assert.Equal(12m, cost.Children[0].UnitCost);
    }

    [Fact]
    public async Task EmptyCodeThrows()
    {
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("", "Ürün", ProductType.Finished,
                ProductUnit.Piece, null, null, null, 2m, null), Token));
    }
}

internal sealed class InMemoryProductRepository : IProductRepository
{
    private readonly List<Product> _products = [];
    private readonly List<BomHeader> _boms = [];

    public Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token)
    {
        IEnumerable<Product> q = _products;
        if (typeFilter is not null) q = q.Where(p => p.Type == typeFilter);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                           || p.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<Product>>(q.ToList());
    }

    public Task<Product?> GetAsync(Guid id, CancellationToken token)
        => Task.FromResult(_products.SingleOrDefault(p => p.Id == id));

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => Task.FromResult(_products.Any(p => p.Code == code && (excludeId is null || p.Id != excludeId)));

    public Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token)
        => Task.FromResult(_products.Any(p => p.Barcode == barcode && (excludeId is null || p.Id != excludeId)));

    public Task AddAsync(Product product, CancellationToken token) { _products.Add(product); return Task.CompletedTask; }

    public Task AddBomAsync(BomHeader bom, CancellationToken token)
    {
        foreach (var line in bom.Lines)
        {
            line.Component = _products.Single(p => p.Id == line.ComponentId);
        }
        _boms.Add(bom);
        return Task.CompletedTask;
    }

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token)
        => Task.FromResult(_boms.SingleOrDefault(b => b.ProductId == productId && b.ValidTo == null));

    public Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token)
        => Task.FromResult<IReadOnlyList<BomHeader>>(_boms.Where(b => b.ProductId == productId)
            .OrderByDescending(b => b.Version).ToList());

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
```

- [ ] **Step 2: Run tests**

Run: `dotnet run --project tests/UretimTakibi.Tests -c Release`
Expected: 11 new tests pass (plus existing 45 tests)

---

### Task 4: Infrastructure — ProductMapping, SqlProductRepository, EF migration

**Files:**
- Create: `src/UretimTakibi.Infrastructure/ProductMapping.cs`
- Create: `src/UretimTakibi.Infrastructure/SqlProductRepository.cs`
- Modify: `src/UretimTakibi.Infrastructure/ProductionDbContext.cs` (add `ProductMapping.Map(model)` call, update Product config)

**Interfaces:**
- Consumes: `Product`, `BomHeader`, `BomLine`, `IProductRepository`, `ProductService.MaxCodeLength` etc. from Tasks 1-2
- Produces: EF mapping, SQL repository, DB migration

- [ ] **Step 1: Create ProductMapping.cs**

Create `src/UretimTakibi.Infrastructure/ProductMapping.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class ProductMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<BomHeader>(bom =>
        {
            bom.ToTable("BomHeaders", "erp");
            bom.Property(b => b.CreatedBy).HasMaxLength(450);
            bom.Property(b => b.Notes).HasMaxLength(500);
            bom.HasIndex(b => new { b.ProductId, b.Version }).IsUnique();
            bom.HasIndex(b => b.ProductId).IsUnique().HasFilter("[ValidTo] IS NULL");
            bom.HasOne(b => b.Product).WithMany()
                .HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<BomLine>(line =>
        {
            line.ToTable("BomLines", "erp");
            line.Property(l => l.Quantity).HasPrecision(18, 6);
            line.Property(l => l.Notes).HasMaxLength(500);
            line.HasOne<BomHeader>().WithMany(b => b.Lines)
                .HasForeignKey(l => l.BomHeaderId).OnDelete(DeleteBehavior.Cascade);
            line.HasOne(l => l.Component).WithMany()
                .HasForeignKey(l => l.ComponentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
```

- [ ] **Step 2: Create SqlProductRepository.cs**

Create `src/UretimTakibi.Infrastructure/SqlProductRepository.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlProductRepository(ProductionDbContext database) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token)
    {
        var query = database.Set<Product>().AsNoTracking().AsQueryable();
        if (typeFilter is not null)
            query = query.Where(p => p.Type == typeFilter);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Code.Contains(search) || p.Name.Contains(search));
        return await query.OrderBy(p => p.Code).ToListAsync(token);
    }

    public Task<Product?> GetAsync(Guid id, CancellationToken token)
        => database.Set<Product>().SingleOrDefaultAsync(p => p.Id == id, token);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => excludeId is null
            ? database.Set<Product>().AnyAsync(p => p.Code == code, token)
            : database.Set<Product>().AnyAsync(p => p.Code == code && p.Id != excludeId, token);

    public Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token)
        => excludeId is null
            ? database.Set<Product>().AnyAsync(p => p.Barcode == barcode, token)
            : database.Set<Product>().AnyAsync(p => p.Barcode == barcode && p.Id != excludeId, token);

    public async Task AddAsync(Product product, CancellationToken token)
        => await database.Set<Product>().AddAsync(product, token);

    public async Task AddBomAsync(BomHeader bom, CancellationToken token)
        => await database.Set<BomHeader>().AddAsync(bom, token);

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token)
        => database.Set<BomHeader>()
            .Include(b => b.Lines.OrderBy(l => l.SortOrder)).ThenInclude(l => l.Component)
            .SingleOrDefaultAsync(b => b.ProductId == productId && b.ValidTo == null, token);

    public async Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token)
        => await database.Set<BomHeader>()
            .Include(b => b.Lines.OrderBy(l => l.SortOrder)).ThenInclude(l => l.Component)
            .Where(b => b.ProductId == productId)
            .OrderByDescending(b => b.Version)
            .AsNoTracking()
            .ToListAsync(token);

    public Task SaveAsync(CancellationToken token)
        => database.SaveChangesAsync(token);
}
```

- [ ] **Step 3: Update ProductionDbContext.cs**

In `src/UretimTakibi.Infrastructure/ProductionDbContext.cs`, modify the existing Product configuration block to add the new columns:

Replace the existing Product entity configuration:

```csharp
        model.Entity<Product>(product =>
        {
            product.Property(item => item.Code).HasMaxLength(32);
            product.Property(item => item.Name).HasMaxLength(120);
            product.Property(item => item.IdealCycleSeconds).HasPrecision(9, 3);
            product.HasIndex(item => item.Code).IsUnique();
        });
```

With:

```csharp
        model.Entity<Product>(product =>
        {
            product.Property(item => item.Code).HasMaxLength(32);
            product.Property(item => item.Name).HasMaxLength(120);
            product.Property(item => item.IdealCycleSeconds).HasPrecision(9, 3);
            product.HasIndex(item => item.Code).IsUnique();
            product.Property(item => item.Weight).HasPrecision(18, 3);
            product.Property(item => item.UnitCost).HasPrecision(18, 4);
            product.Property(item => item.Category).HasMaxLength(ProductService.MaxCategoryLength);
            product.Property(item => item.Barcode).HasMaxLength(ProductService.MaxBarcodeLength);
            product.HasIndex(item => item.Barcode).IsUnique().HasFilter("[Barcode] IS NOT NULL");
        });
```

Add the `ProductMapping.Map(model)` call after the `CompanyMapping.Map(model)` call:

```csharp
        CompanyMapping.Map(model);
        ProductMapping.Map(model);
```

- [ ] **Step 4: Register DI in Program.cs**

In `src/UretimTakibi.Web/Program.cs`, add after the CompanyService registration:

```csharp
builder.Services.AddScoped<IProductRepository, SqlProductRepository>();
builder.Services.AddScoped<ProductService>();
```

- [ ] **Step 5: Create EF migration**

Run: `dotnet ef migrations add AddProductExtensionsAndBom --project src/UretimTakibi.Infrastructure --startup-project src/UretimTakibi.Web`

Verify the migration SQL sets default values for existing rows:
- `Type` column default: `3` (Finished)
- `Unit` column default: `1` (Piece)

- [ ] **Step 6: Verify build and tests**

Run: `dotnet build -c Release && dotnet run --project tests/UretimTakibi.Tests -c Release`
Expected: 0 errors, all tests pass

---

### Task 5: Web — ProductsController, Views, Sidebar link

**Files:**
- Create: `src/UretimTakibi.Web/Controllers/ProductsController.cs`
- Create: `src/UretimTakibi.Web/Views/Products/Index.cshtml`
- Create: `src/UretimTakibi.Web/Views/Products/Details.cshtml`
- Create: `src/UretimTakibi.Web/Views/Products/Edit.cshtml`
- Modify: `src/UretimTakibi.Web/Views/Shared/_Layout.cshtml` (add sidebar link)

**Interfaces:**
- Consumes: `ProductService`, `ProductSummary`, `ProductDetail`, `SaveProduct`, `BomLineInput`, `CostBreakdown`, `ProductType`, `ProductUnit` from Tasks 1-2

- [ ] **Step 1: Create ProductsController.cs**

Create `src/UretimTakibi.Web/Controllers/ProductsController.cs`:

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize]
[Route("urunler")]
public sealed class ProductsController(ProductService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, ProductType? tip, CancellationToken token)
    {
        ViewBag.Search = q;
        ViewBag.TypeFilter = tip;
        return View(await service.ListAsync(q, tip, token));
    }

    [HttpGet("yeni")]
    public IActionResult Create() => View("Edit", new ProductFormModel());

    [HttpPost("yeni")]
    public async Task<IActionResult> Create(ProductFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View("Edit", form);
        try
        {
            var id = await service.CreateAsync(form.ToSave(), token);
            TempData["Success"] = "Ürün oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View("Edit", form);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken token)
    {
        var product = await service.GetAsync(id, token);
        if (product is null) return NotFound();
        ViewBag.Cost = await service.CalculateCostAsync(id, token);
        ViewBag.AllProducts = await service.ListAsync(token: token);
        return View(product);
    }

    [HttpGet("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken token)
    {
        var product = await service.GetAsync(id, token);
        if (product is null) return NotFound();
        return View(ProductFormModel.From(product));
    }

    [HttpPost("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, ProductFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            await service.UpdateAsync(id, form.ToSave(), token);
            TempData["Success"] = "Ürün güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View(form);
        }
    }

    [HttpPost("{id:guid}/bom")]
    public async Task<IActionResult> CreateBom(Guid id, BomFormModel form, CancellationToken token)
    {
        try
        {
            var lines = form.Lines?.Where(l => l.ComponentId != Guid.Empty && l.Quantity > 0)
                .Select((l, i) => new BomLineInput(l.ComponentId, l.Quantity, i + 1, l.Notes))
                .ToArray() ?? [];
            await service.CreateBomAsync(id, lines, User.Identity?.Name ?? "system", form.Notes, token);
            TempData["Success"] = "Yeni BOM sürümü oluşturuldu.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Details), new { id });
    }
}

public sealed class ProductFormModel
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public ProductType Type { get; set; } = ProductType.Finished;
    public ProductUnit Unit { get; set; } = ProductUnit.Piece;
    public decimal? Weight { get; set; }
    public string? Category { get; set; }
    public string? Barcode { get; set; }
    public decimal IdealCycleSeconds { get; set; }
    public decimal? UnitCost { get; set; }

    public SaveProduct ToSave() => new(Code, Name, Type, Unit, Weight, Category, Barcode, IdealCycleSeconds, UnitCost);

    public static ProductFormModel From(ProductDetail p) => new()
    {
        Code = p.Code, Name = p.Name, Type = p.Type, Unit = p.Unit,
        Weight = p.Weight, Category = p.Category, Barcode = p.Barcode,
        IdealCycleSeconds = p.IdealCycleSeconds, UnitCost = p.UnitCost
    };
}

public sealed class BomFormModel
{
    public string? Notes { get; set; }
    public List<BomLineFormItem>? Lines { get; set; }
}

public sealed class BomLineFormItem
{
    public Guid ComponentId { get; set; }
    public decimal Quantity { get; set; }
    public string? Notes { get; set; }
}
```

- [ ] **Step 2: Create Products/Index.cshtml**

Create `src/UretimTakibi.Web/Views/Products/Index.cshtml`:

```html
@using UretimTakibi.Domain
@model IReadOnlyList<UretimTakibi.Application.ProductSummary>
@{ ViewData["Title"] = "Ürünler"; }

<div class="max-w-6xl mx-auto space-y-6">
    <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <h1 class="text-2xl font-display font-bold">Ürünler</h1>
        <a asp-action="Create" class="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-primary text-white text-sm font-medium hover:bg-primary/90 transition-colors">
            <span class="material-symbols-outlined text-[18px]">add</span>
            Yeni Ürün
        </a>
    </div>

    <form method="get" class="flex flex-col sm:flex-row gap-3">
        <input type="text" name="q" value="@ViewBag.Search" placeholder="Kod veya ad ara..."
               class="flex-1 rounded-lg border border-outline bg-white px-3 py-2 text-sm focus:ring-2 focus:ring-primary focus:border-primary">
        <select name="tip" class="rounded-lg border border-outline bg-white px-3 py-2 text-sm">
            <option value="">Tümü</option>
            <option value="@((int)ProductType.RawMaterial)" selected="@(ViewBag.TypeFilter?.ToString() == "1")">Hammadde</option>
            <option value="@((int)ProductType.SemiFinished)" selected="@(ViewBag.TypeFilter?.ToString() == "2")">Yarı Mamul</option>
            <option value="@((int)ProductType.Finished)" selected="@(ViewBag.TypeFilter?.ToString() == "3")">Mamul</option>
        </select>
        <button type="submit" class="px-4 py-2 rounded-lg bg-surface-subtle text-sm font-medium hover:bg-outline/30 transition-colors">Filtrele</button>
    </form>

    @if (TempData["Success"] is string success)
    {
        <div class="px-4 py-3 rounded-lg bg-success/10 text-success text-sm">@success</div>
    }

    @if (Model.Count == 0)
    {
        <div class="text-center py-16 text-on-surface-muted">
            <span class="material-symbols-outlined text-[48px] mb-2">inventory_2</span>
            <p class="text-lg font-medium">Henüz ürün yok</p>
            <p class="text-sm mt-1">Yeni ürün ekleyerek başla.</p>
        </div>
    }
    else
    {
        <div class="overflow-x-auto rounded-xl border border-outline">
            <table class="w-full text-sm">
                <thead class="bg-surface-subtle text-left text-xs font-semibold uppercase tracking-wider text-on-surface-muted">
                    <tr>
                        <th class="px-4 py-3">Kod</th>
                        <th class="px-4 py-3">Ad</th>
                        <th class="px-4 py-3">Tip</th>
                        <th class="px-4 py-3">Birim</th>
                        <th class="px-4 py-3">Kategori</th>
                        <th class="px-4 py-3 text-right tabular-nums">Birim Maliyet</th>
                        <th class="px-4 py-3">BOM</th>
                    </tr>
                </thead>
                <tbody class="divide-y divide-outline">
                    @foreach (var product in Model)
                    {
                        <tr class="hover:bg-surface-subtle/50 transition-colors">
                            <td class="px-4 py-3">
                                <a asp-action="Details" asp-route-id="@product.Id" class="font-medium text-primary hover:underline">@product.Code</a>
                            </td>
                            <td class="px-4 py-3">@product.Name</td>
                            <td class="px-4 py-3">
                                @switch (product.Type)
                                {
                                    case ProductType.RawMaterial:
                                        <span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-accent/10 text-accent">Hammadde</span>
                                        break;
                                    case ProductType.SemiFinished:
                                        <span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-primary/10 text-primary">Yarı Mamul</span>
                                        break;
                                    case ProductType.Finished:
                                        <span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-success/10 text-success">Mamul</span>
                                        break;
                                }
                            </td>
                            <td class="px-4 py-3 text-on-surface-muted">
                                @(product.Unit switch { ProductUnit.Piece => "Adet", ProductUnit.Kg => "Kg", ProductUnit.Meter => "Metre", _ => "-" })
                            </td>
                            <td class="px-4 py-3 text-on-surface-muted">@(product.Category ?? "-")</td>
                            <td class="px-4 py-3 text-right tabular-nums">
                                @(product.UnitCost?.ToString("N2") ?? "-") @(product.UnitCost is not null ? "₺" : "")
                            </td>
                            <td class="px-4 py-3">
                                @if (product.HasBom)
                                {
                                    <span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-primary/10 text-primary">Tanımlı</span>
                                }
                                else
                                {
                                    <span class="text-on-surface-muted text-xs">-</span>
                                }
                            </td>
                        </tr>
                    }
                </tbody>
            </table>
        </div>
        <p class="text-xs text-on-surface-muted">@Model.Count ürün listelendi.</p>
    }
</div>
```

- [ ] **Step 3: Create Products/Details.cshtml**

Create `src/UretimTakibi.Web/Views/Products/Details.cshtml`:

```html
@using UretimTakibi.Domain
@model UretimTakibi.Application.ProductDetail
@{
    ViewData["Title"] = Model.Code + " — " + Model.Name;
    var cost = ViewBag.Cost as UretimTakibi.Application.CostBreakdown;
    var allProducts = ViewBag.AllProducts as IReadOnlyList<UretimTakibi.Application.ProductSummary> ?? [];
    var components = allProducts.Where(p => p.Type == ProductType.RawMaterial || p.Type == ProductType.SemiFinished).ToList();
}

<div class="max-w-6xl mx-auto space-y-6">
    <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
            <a asp-action="Index" class="text-sm text-on-surface-muted hover:text-primary">&larr; Ürünler</a>
            <h1 class="text-2xl font-display font-bold mt-1">@Model.Code — @Model.Name</h1>
        </div>
        <a asp-action="Edit" asp-route-id="@Model.Id" class="inline-flex items-center gap-2 px-4 py-2 rounded-lg border border-outline text-sm font-medium hover:bg-surface-subtle transition-colors">
            <span class="material-symbols-outlined text-[18px]">edit</span>
            Düzenle
        </a>
    </div>

    @if (TempData["Success"] is string success)
    {
        <div class="px-4 py-3 rounded-lg bg-success/10 text-success text-sm">@success</div>
    }
    @if (TempData["Error"] is string error)
    {
        <div class="px-4 py-3 rounded-lg bg-danger/10 text-danger text-sm">@error</div>
    }

    <!-- Product Info Card -->
    <div class="rounded-xl border border-outline bg-white p-6 grid grid-cols-2 md:grid-cols-4 gap-4">
        <div>
            <p class="text-xs text-on-surface-muted">Tip</p>
            <p class="mt-1 text-sm font-medium">
                @(Model.Type switch { ProductType.RawMaterial => "Hammadde", ProductType.SemiFinished => "Yarı Mamul", ProductType.Finished => "Mamul", _ => "-" })
            </p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">Birim</p>
            <p class="mt-1 text-sm font-medium">
                @(Model.Unit switch { ProductUnit.Piece => "Adet", ProductUnit.Kg => "Kg", ProductUnit.Meter => "Metre", _ => "-" })
            </p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">Ağırlık</p>
            <p class="mt-1 text-sm font-medium">@(Model.Weight?.ToString("N3") ?? "-") @(Model.Weight is not null ? "kg" : "")</p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">İdeal Çevrim</p>
            <p class="mt-1 text-sm font-medium">@Model.IdealCycleSeconds.ToString("N3") sn</p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">Kategori</p>
            <p class="mt-1 text-sm font-medium">@(Model.Category ?? "-")</p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">Barkod</p>
            <p class="mt-1 text-sm font-medium font-mono">@(Model.Barcode ?? "-")</p>
        </div>
        <div>
            <p class="text-xs text-on-surface-muted">Birim Maliyet</p>
            <p class="mt-1 text-sm font-medium">@(Model.UnitCost?.ToString("N4") ?? "-") @(Model.UnitCost is not null ? "₺" : "")</p>
        </div>
        @if (cost?.LineCost is not null)
        {
            <div>
                <p class="text-xs text-on-surface-muted">BOM Maliyeti</p>
                <p class="mt-1 text-sm font-semibold text-primary">@cost.LineCost?.ToString("N4") ₺</p>
            </div>
        }
    </div>

    <!-- Active BOM -->
    <div class="rounded-xl border border-outline bg-white">
        <div class="px-6 py-4 border-b border-outline flex items-center justify-between">
            <h2 class="text-lg font-display font-semibold">Ürün Ağacı (BOM)</h2>
            @if (Model.ActiveBom is not null)
            {
                <span class="text-xs text-on-surface-muted">v@(Model.ActiveBom.Version) — @Model.ActiveBom.ValidFrom.ToString("dd.MM.yyyy HH:mm")</span>
            }
        </div>
        @if (Model.ActiveBom is not null)
        {
            <div class="overflow-x-auto">
                <table class="w-full text-sm">
                    <thead class="bg-surface-subtle text-left text-xs font-semibold uppercase tracking-wider text-on-surface-muted">
                        <tr>
                            <th class="px-6 py-3">#</th>
                            <th class="px-6 py-3">Bileşen Kodu</th>
                            <th class="px-6 py-3">Bileşen Adı</th>
                            <th class="px-6 py-3">Tip</th>
                            <th class="px-6 py-3 text-right tabular-nums">Miktar</th>
                            <th class="px-6 py-3">Not</th>
                        </tr>
                    </thead>
                    <tbody class="divide-y divide-outline">
                        @foreach (var line in Model.ActiveBom.Lines)
                        {
                            <tr class="hover:bg-surface-subtle/50">
                                <td class="px-6 py-3 text-on-surface-muted">@line.SortOrder</td>
                                <td class="px-6 py-3">
                                    <a asp-action="Details" asp-route-id="@line.ComponentId" class="font-medium text-primary hover:underline">@line.ComponentCode</a>
                                </td>
                                <td class="px-6 py-3">@line.ComponentName</td>
                                <td class="px-6 py-3">
                                    @(line.ComponentType switch { ProductType.RawMaterial => "Hammadde", ProductType.SemiFinished => "Yarı Mamul", _ => "-" })
                                </td>
                                <td class="px-6 py-3 text-right tabular-nums">@line.Quantity.ToString("N6")</td>
                                <td class="px-6 py-3 text-on-surface-muted">@(line.Notes ?? "-")</td>
                            </tr>
                        }
                    </tbody>
                </table>
            </div>
        }
        else if (Model.Type != ProductType.RawMaterial)
        {
            <div class="text-center py-8 text-on-surface-muted">
                <span class="material-symbols-outlined text-[36px] mb-2">account_tree</span>
                <p class="text-sm">BOM tanımlanmadı.</p>
            </div>
        }
    </div>

    <!-- New BOM Form (only for Finished/SemiFinished) -->
    @if (Model.Type != ProductType.RawMaterial && components.Count > 0)
    {
        <div class="rounded-xl border border-outline bg-white p-6">
            <h2 class="text-lg font-display font-semibold mb-4">Yeni BOM Sürümü</h2>
            <form method="post" asp-action="CreateBom" asp-route-id="@Model.Id">
                <div class="space-y-3" id="bom-lines">
                    <div class="grid grid-cols-12 gap-3 items-end">
                        <div class="col-span-5">
                            <label class="block text-xs text-on-surface-muted mb-1">Bileşen</label>
                            <select name="Lines[0].ComponentId" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                                <option value="">Seçin...</option>
                                @foreach (var c in components)
                                {
                                    <option value="@c.Id">@c.Code — @c.Name (@(c.Type == ProductType.RawMaterial ? "Hammadde" : "Yarı Mamul"))</option>
                                }
                            </select>
                        </div>
                        <div class="col-span-3">
                            <label class="block text-xs text-on-surface-muted mb-1">Miktar</label>
                            <input type="number" name="Lines[0].Quantity" step="0.000001" min="0.000001" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                        </div>
                        <div class="col-span-3">
                            <label class="block text-xs text-on-surface-muted mb-1">Not</label>
                            <input type="text" name="Lines[0].Notes" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                        </div>
                    </div>
                </div>
                <div class="mt-3">
                    <button type="button" onclick="addBomLine()" class="text-sm text-primary hover:underline">+ Satır ekle</button>
                </div>
                <div class="mt-4">
                    <label class="block text-xs text-on-surface-muted mb-1">BOM Notu</label>
                    <input type="text" name="Notes" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm" placeholder="İsteğe bağlı...">
                </div>
                <div class="mt-4">
                    <button type="submit" class="px-4 py-2 rounded-lg bg-primary text-white text-sm font-medium hover:bg-primary/90 transition-colors">BOM Oluştur</button>
                </div>
            </form>
        </div>
        <script>
        let bomLineIndex = 1;
        function addBomLine() {
            const container = document.getElementById('bom-lines');
            const html = `<div class="grid grid-cols-12 gap-3 items-end">
                <div class="col-span-5">
                    <select name="Lines[${bomLineIndex}].ComponentId" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                        <option value="">Seçin...</option>
                        @foreach (var c in components){<option value="@c.Id">@c.Code — @c.Name (@(c.Type == ProductType.RawMaterial ? "Hammadde" : "Yarı Mamul"))</option>}
                    </select>
                </div>
                <div class="col-span-3">
                    <input type="number" name="Lines[${bomLineIndex}].Quantity" step="0.000001" min="0.000001" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                </div>
                <div class="col-span-3">
                    <input type="text" name="Lines[${bomLineIndex}].Notes" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                </div>
                <div class="col-span-1">
                    <button type="button" onclick="this.closest('.grid').remove()" class="text-danger hover:text-danger/70 text-sm">✕</button>
                </div>
            </div>`;
            container.insertAdjacentHTML('beforeend', html);
            bomLineIndex++;
        }
        </script>
    }

    <!-- BOM History -->
    @if (Model.BomHistory.Count > 1)
    {
        <div class="rounded-xl border border-outline bg-white">
            <div class="px-6 py-4 border-b border-outline">
                <h2 class="text-lg font-display font-semibold">BOM Geçmişi</h2>
            </div>
            <div class="overflow-x-auto">
                <table class="w-full text-sm">
                    <thead class="bg-surface-subtle text-left text-xs font-semibold uppercase tracking-wider text-on-surface-muted">
                        <tr>
                            <th class="px-6 py-3">Sürüm</th>
                            <th class="px-6 py-3">Geçerlilik Başlangıcı</th>
                            <th class="px-6 py-3">Geçerlilik Bitişi</th>
                            <th class="px-6 py-3">Oluşturan</th>
                            <th class="px-6 py-3">Satır Sayısı</th>
                        </tr>
                    </thead>
                    <tbody class="divide-y divide-outline">
                        @foreach (var bom in Model.BomHistory)
                        {
                            <tr class="@(bom.ValidTo is null ? "bg-primary/5" : "") hover:bg-surface-subtle/50">
                                <td class="px-6 py-3 font-medium">v@(bom.Version) @(bom.ValidTo is null ? "(aktif)" : "")</td>
                                <td class="px-6 py-3">@bom.ValidFrom.ToString("dd.MM.yyyy HH:mm")</td>
                                <td class="px-6 py-3">@(bom.ValidTo?.ToString("dd.MM.yyyy HH:mm") ?? "-")</td>
                                <td class="px-6 py-3">@bom.CreatedBy</td>
                                <td class="px-6 py-3">@bom.Lines.Count</td>
                            </tr>
                        }
                    </tbody>
                </table>
            </div>
        </div>
    }
</div>
```

- [ ] **Step 4: Create Products/Edit.cshtml**

Create `src/UretimTakibi.Web/Views/Products/Edit.cshtml`:

```html
@using UretimTakibi.Domain
@model UretimTakibi.Web.Controllers.ProductFormModel
@{
    var isNew = ViewContext.RouteData.Values["action"]?.ToString() == "Create";
    ViewData["Title"] = isNew ? "Yeni Ürün" : "Ürün Düzenle";
}

<div class="max-w-2xl mx-auto space-y-6">
    <div>
        <a asp-action="Index" class="text-sm text-on-surface-muted hover:text-primary">&larr; Ürünler</a>
        <h1 class="text-2xl font-display font-bold mt-1">@ViewData["Title"]</h1>
    </div>

    @if (!ViewData.ModelState.IsValid)
    {
        <div asp-validation-summary="All" class="px-4 py-3 rounded-lg bg-danger/10 text-danger text-sm"></div>
    }

    <form method="post" class="rounded-xl border border-outline bg-white p-6 space-y-4">
        <div class="grid grid-cols-2 gap-4">
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Kod *</label>
                <input asp-for="Code" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm focus:ring-2 focus:ring-primary focus:border-primary" placeholder="P-001">
            </div>
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Ad *</label>
                <input asp-for="Name" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm focus:ring-2 focus:ring-primary focus:border-primary" placeholder="Ürün adı">
            </div>
        </div>
        <div class="grid grid-cols-2 gap-4">
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Tip</label>
                <select asp-for="Type" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                    <option value="@((int)ProductType.RawMaterial)">Hammadde</option>
                    <option value="@((int)ProductType.SemiFinished)">Yarı Mamul</option>
                    <option value="@((int)ProductType.Finished)">Mamul</option>
                </select>
            </div>
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Birim</label>
                <select asp-for="Unit" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
                    <option value="@((int)ProductUnit.Piece)">Adet</option>
                    <option value="@((int)ProductUnit.Kg)">Kg</option>
                    <option value="@((int)ProductUnit.Meter)">Metre</option>
                </select>
            </div>
        </div>
        <div class="grid grid-cols-2 gap-4">
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Ağırlık (kg)</label>
                <input asp-for="Weight" type="number" step="0.001" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
            </div>
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">İdeal Çevrim (sn)</label>
                <input asp-for="IdealCycleSeconds" type="number" step="0.001" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
            </div>
        </div>
        <div class="grid grid-cols-2 gap-4">
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Kategori</label>
                <input asp-for="Category" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm" placeholder="Metal, Plastik...">
            </div>
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Barkod</label>
                <input asp-for="Barcode" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm font-mono" placeholder="8690000000001">
            </div>
        </div>
        <div class="grid grid-cols-2 gap-4">
            <div>
                <label class="block text-xs font-medium text-on-surface-muted mb-1">Birim Maliyet (₺)</label>
                <input asp-for="UnitCost" type="number" step="0.0001" class="w-full rounded-lg border border-outline bg-white px-3 py-2 text-sm">
            </div>
        </div>
        <div class="flex gap-3 pt-2">
            <button type="submit" class="px-6 py-2 rounded-lg bg-primary text-white text-sm font-medium hover:bg-primary/90 transition-colors">
                @(isNew ? "Oluştur" : "Kaydet")
            </button>
            <a asp-action="Index" class="px-6 py-2 rounded-lg border border-outline text-sm font-medium hover:bg-surface-subtle transition-colors">İptal</a>
        </div>
    </form>
</div>
```

- [ ] **Step 5: Add sidebar links in _Layout.cshtml**

In `src/UretimTakibi.Web/Views/Shared/_Layout.cshtml`:

Add `var isProducts = currentController == "Products";` after the `var isCompanies` line.

In the **desktop sidebar** ERP section, add the Ürünler link after the Firmalar link (after line 119, before the `</div>` closing the ERP section):

```html
                        <a asp-controller="Products" asp-action="Index"
                           class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition-colors @(isProducts ? "bg-primary text-white" : "text-slate-300 hover:bg-sidebar-hover hover:text-white")">
                            <span class="material-symbols-outlined text-[20px]">inventory_2</span>
                            Ürünler
                        </a>
```

In the **mobile slide-out** ERP section (around line 262-265), add the same link after Firmalar:

```html
                        <a asp-controller="Products" asp-action="Index" class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium @(isProducts ? "bg-primary text-white" : "text-slate-300")">
                            <span class="material-symbols-outlined text-[20px]">inventory_2</span>
                            Ürünler
                        </a>
```

- [ ] **Step 6: Verify build and all tests pass**

Run: `dotnet build -c Release && dotnet run --project tests/UretimTakibi.Tests -c Release`
Expected: 0 errors, all tests pass (existing 45 + 11 new = 56 total)

---

### Task 6: Verification — Build, test, update docs

**Files:**
- Modify: `docs/GELISTIRME-DURUMU.md`

- [ ] **Step 1: Full build check**

Run: `dotnet build -c Release /p:TreatWarningsAsErrors=true /p:NuGetAudit=false`
Expected: 0 warnings, 0 errors

- [ ] **Step 2: Run all tests**

Run: `dotnet run --project tests/UretimTakibi.Tests -c Release`
Expected: All tests pass (56 total: 45 existing + 11 new ProductServiceTests)

- [ ] **Step 3: Update graphify**

Run: `graphify update .`

- [ ] **Step 4: Update GELISTIRME-DURUMU.md**

Add a new entry at the top of `docs/GELISTIRME-DURUMU.md`:

```markdown
## 11 Aralık 2026 — Paket 6.2, ürün kartı genişletme ve BOM

- Mevcut Product entity'sine tip (hammadde/yarı mamul/mamul), birim (adet/kg/metre), ağırlık, kategori, barkod ve birim maliyet alanları eklendi. Mevcut MES kayıtları mamul/adet olarak korundu.
- Domain: ProductType, ProductUnit enum'ları. BomHeader, BomLine entity'leri (`erp.` şeması).
- Application: ProductService — ürün CRUD, BOM oluşturma/sürümleme, döngü kontrolü, recursive maliyet hesabı. IProductRepository interface.
- Infrastructure: ProductMapping (erp.BomHeaders, erp.BomLines), SqlProductRepository, Product tablosuna yeni kolonlar. Migration: AddProductExtensionsAndBom.
- Web: ProductsController (6 action), 3 Razor view (Index tablo+filtre, Details ürün kartı+BOM+maliyet, Edit form+BOM oluşturma).
- Sidebar'a ERP bölümüne Ürünler menü linki eklendi (masaüstü + mobil).
- 11 xUnit testi: oluşturma, duplicate kod/barkod reddi, güncelleme, BOM oluşturma, sürümleme, hammaddeye BOM reddi, döngüsel BOM reddi, tek seviye maliyet, iç içe maliyet, boş kod validasyonu.
- Build 0 hata.
- Sonraki adım: Paket 6.3 (depo ve stok hareketi).
```

- [ ] **Step 5: Provide commit commands**

Give the user:

```powershell
cd C:\Users\pc\OneDrive\Masaüstü\üretimtakibi\.claude\worktrees\power-bi-github-actions-815c0e
git add src/UretimTakibi.Domain/ProductionModel.cs src/UretimTakibi.Application/ProductService.cs src/UretimTakibi.Infrastructure/ProductMapping.cs src/UretimTakibi.Infrastructure/SqlProductRepository.cs src/UretimTakibi.Infrastructure/ProductionDbContext.cs src/UretimTakibi.Infrastructure/Migrations/ src/UretimTakibi.Web/Program.cs src/UretimTakibi.Web/Controllers/ProductsController.cs src/UretimTakibi.Web/Views/Products/ src/UretimTakibi.Web/Views/Shared/_Layout.cshtml tests/UretimTakibi.Tests/ProductServiceTests.cs docs/GELISTIRME-DURUMU.md
git commit -m "feat: add product card extensions and BOM (Paket 6.2)"
```
