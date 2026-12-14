using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize]
[Route("is-emirleri")]
public sealed class OrdersController(ProductionService service, StockService stock) : Controller
{
    [HttpGet(""), HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await service.ListAsync(token));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken token)
    {
        var order = await service.GetAsync(id, token, CurrentActor());
        if (order is null) return NotFound();
        if (order.Inventory.CanConfigure)
            ViewBag.ProductionWarehouses = await stock.ListWarehousesAsync(token: token);
        return View(order);
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{id:guid}/uretim-deposu")]
    public Task<IActionResult> ConfigureInventory(Guid id, ConfigureInventoryForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.WarehouseId == Guid.Empty || form.ExpectedActivityVersion is null)
            return Task.FromResult(InvalidForm(id, "Aktif bir üretim deposu seç."));

        return SaveChange(id, () => service.ConfigureInventoryAsync(
            new(id, form.WarehouseId, form.ExpectedActivityVersion.Value, CurrentActor()), token),
            "Üretim deposu kaydedildi.");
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
        if (form.ExpectedShiftId is null || form.ExpectedShiftId == Guid.Empty)
            return InvalidForm(id, "Aktif vardiyayı görmek için sayfayı yenile.");

        try
        {
            await service.RecordAsync(new(id, form.PartLotId, form.RequestId, form.Good.Value, form.Scrap.Value, Actor())
            {
                ExpectedShiftId = form.ExpectedShiftId
            }, token);
            TempData["Success"] = "Üretim bildirimi kaydedildi.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = ProductionRoles.ProductionEditors)]
    [HttpPost("{id:guid}/bildirim-duzelt")]
    public Task<IActionResult> Correct(Guid id, CorrectionForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.Good is null || form.Scrap is null || form.ExpectedVersion is null)
            return Task.FromResult(InvalidForm(id, "Düzeltme için adetleri ve gerekçeyi doldur."));

        return SaveChange(id, async () =>
        {
            await service.CorrectAsync(new(id, form.ReportId, form.ExpectedVersion.Value, form.RequestId,
                form.Good.Value, form.Scrap.Value, form.Reason, CurrentActor()), token);
        }, "Düzeltme kaydedildi.");
    }

    [Authorize(Roles = ProductionRoles.ProductionEditors)]
    [HttpPost("{id:guid}/eksik-bildirim")]
    public Task<IActionResult> RecordMissing(Guid id, MissingReportForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.Good is null || form.Scrap is null || form.ProducedAtLocal is null)
            return Task.FromResult(InvalidForm(id, "Eksik bildirim için zamanı, adetleri ve gerekçeyi doldur."));

        var producedAt = ProductionLocalTime.ToUtc(form.ProducedAtLocal.Value);
        return SaveChange(id, async () =>
        {
            await service.RecordMissingAsync(new(id, form.PartLotId, form.RequestId, form.Good.Value, form.Scrap.Value,
                producedAt, form.Reason, CurrentActor()), token);
        }, "Eksik bildirim kaydedildi.");
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{id:guid}/kapat")]
    public Task<IActionResult> Close(Guid id, CloseForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.ExpectedActivityVersion is null || !form.Confirm)
            return Task.FromResult(InvalidForm(id, "İş emrini kapatmak için son kontrolü onayla."));

        return SaveChange(id, async () =>
        {
            await service.CloseAsync(new(id, form.ExpectedActivityVersion.Value, CurrentActor()) { LaborCost = form.LaborCost }, token);
        }, "İş emri kapatıldı.");
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{id:guid}/stok-esitle")]
    public Task<IActionResult> ReconcileInventory(Guid id, CloseForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.ExpectedActivityVersion is null || !form.Confirm)
            return Task.FromResult(InvalidForm(id, "Güncel üretim adetlerini ve stok farkını kontrol edip onayla."));

        return SaveChange(id, () => service.ReconcileInventoryAsync(
            new(id, form.ExpectedActivityVersion.Value, CurrentActor()), token), "Stok farkı işlendi.");
    }

    private async Task<IActionResult> SaveChange(Guid id, Func<Task> change, string success)
    {
        try
        {
            await change();
            TempData["Success"] = success;
        }
        catch (ProductionRuleException error) when (error.Error == ProductionError.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, error.Message);
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private ProductionActor CurrentActor() => new(Actor(), User.IsInRole(ProductionRoles.Operator),
        User.IsInRole(ProductionRoles.Supervisor));

    private IActionResult InvalidForm(Guid id, string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    private string Actor() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
