using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize]
[Route("is-emirleri")]
public sealed class OrdersController(ProductionService service) : Controller
{
    [HttpGet(""), HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await service.ListAsync(token));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken token)
    {
        var order = await service.GetAsync(id, token);
        return order is null ? NotFound() : View(order);
    }

    [Authorize(Roles = ProductionRoles.Operator)]
    [HttpPost("{id:guid}/lot-onayla")]
    public async Task<IActionResult> SelectMaterial(Guid id, MaterialForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.MaterialId == Guid.Empty)
            return InvalidForm(id, "Onaylamak için bir sac lotu seç.");

        try
        {
            var lot = await service.SelectMaterialAsync(new(id, form.MaterialId, form.ExpectedPartLotId, form.RequestId, Actor()), token);
            TempData["Success"] = $"Kasa lot numarası {lot.Code}";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = ProductionRoles.Operator)]
    [HttpPost("{id:guid}/uretim-bildir")]
    public async Task<IActionResult> Record(Guid id, ReportForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.Good is null || form.Scrap is null)
            return InvalidForm(id, "Sağlam ve hatalı adetleri tam sayı olarak doldur.");

        try
        {
            await service.RecordAsync(new(id, form.PartLotId, form.RequestId, form.Good.Value, form.Scrap.Value, Actor()), token);
            TempData["Success"] = "Üretim bildirimi kaydedildi.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult InvalidForm(Guid id, string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    private string Actor() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
