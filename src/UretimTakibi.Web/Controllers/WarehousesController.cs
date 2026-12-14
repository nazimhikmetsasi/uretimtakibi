using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.StockUsers)]
[Route("depolar")]
public sealed class WarehousesController(StockService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, CancellationToken token)
    {
        ViewBag.Search = q;
        return View(await service.ListWarehousesAsync(q, true, token));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpGet("yeni")]
    public IActionResult Create() => View("Edit", new WarehouseFormModel());

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("yeni")]
    public async Task<IActionResult> Create(WarehouseFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View("Edit", form);
        try
        {
            var id = await service.CreateWarehouseAsync(form.ToSave(), token);
            TempData["Success"] = "Depo oluşturuldu.";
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
        var detail = await service.GetWarehouseAsync(id, token);
        if (detail is null) return NotFound();
        ViewBag.Balances = await service.GetBalancesAsync(id, token: token);
        return View(detail);
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpGet("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken token)
    {
        var detail = await service.GetWarehouseAsync(id, token);
        if (detail is null) return NotFound();
        return View(WarehouseFormModel.From(detail));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, WarehouseFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            await service.UpdateWarehouseAsync(id, form.ToSave(), token);
            TempData["Success"] = "Depo güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View(form);
        }
    }
}

public sealed class WarehouseFormModel
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Location { get; set; }
    public string? ResponsiblePerson { get; set; }

    public SaveWarehouse ToSave() => new(Code, Name, Location, ResponsiblePerson);
    public static WarehouseFormModel From(WarehouseDetail d) => new()
    {
        Code = d.Code,
        Name = d.Name,
        Location = d.Location,
        ResponsiblePerson = d.ResponsiblePerson
    };
}
