using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.ProductUsers)]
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

    [Authorize(Roles = ProductionRoles.MaterialPlanners)]
    [HttpGet("yeni")]
    public IActionResult Create() => View("Edit", new ProductFormModel());

    [Authorize(Roles = ProductionRoles.MaterialPlanners)]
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

    [Authorize(Roles = ProductionRoles.MaterialPlanners)]
    [HttpGet("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken token)
    {
        var product = await service.GetAsync(id, token);
        if (product is null) return NotFound();
        return View(ProductFormModel.From(product));
    }

    [Authorize(Roles = ProductionRoles.MaterialPlanners)]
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

    [Authorize(Roles = ProductionRoles.MaterialPlanners)]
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
        Code = p.Code,
        Name = p.Name,
        Type = p.Type,
        Unit = p.Unit,
        Weight = p.Weight,
        Category = p.Category,
        Barcode = p.Barcode,
        IdealCycleSeconds = p.IdealCycleSeconds,
        UnitCost = p.UnitCost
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
