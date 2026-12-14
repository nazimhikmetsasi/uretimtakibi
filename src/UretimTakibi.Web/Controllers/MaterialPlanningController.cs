using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.MaterialPlanners)]
[Route("uretim-planlama")]
public sealed class MaterialPlanningController(MaterialPlanningService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(DateOnly? bitis, CancellationToken token)
    {
        if (!ModelState.IsValid)
            return View(new MrpPageModel(bitis, null, "Geçerli bir bitiş tarihi seçin."));

        try
        {
            var plan = await service.RunAsync(bitis, token);
            return View(new MrpPageModel(plan.Through, plan, null));
        }
        catch (ProductionRuleException error)
        {
            return View(new MrpPageModel(bitis, null, error.Message));
        }
    }

    [HttpGet("temin-ayarlari")]
    public async Task<IActionResult> Materials(Guid? malzemeId, CancellationToken token)
    {
        var materials = await service.ListMaterialSettingsAsync(token);
        var material = materials.FirstOrDefault(item => item.MaterialId == malzemeId);
        if (malzemeId.HasValue && material is null)
            return NotFound();

        var form = material is null ? null : new MaterialSettingsForm
        {
            MinimumPurchaseQuantity = material.MinimumPurchaseQuantity,
            ProcurementLeadDays = material.ProcurementLeadDays
        };
        return View(new MaterialSettingsPageModel(materials, material, form));
    }

    [HttpPost("temin-ayarlari/{id:guid}")]
    public async Task<IActionResult> SaveMaterial(Guid id, MaterialSettingsForm form, CancellationToken token)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await service.SaveMaterialSettingsAsync(id, form.MinimumPurchaseQuantity, form.ProcurementLeadDays, token);
                TempData["Success"] = "Temin ayarları kaydedildi.";
                return RedirectToAction(nameof(Materials), new { malzemeId = id });
            }
            catch (ProductionRuleException error) when (error.Error == ProductionError.NotFound)
            {
                return NotFound();
            }
            catch (ProductionRuleException error)
            {
                ModelState.AddModelError("", error.Message);
            }
        }

        var materials = await service.ListMaterialSettingsAsync(token);
        var selected = materials.FirstOrDefault(item => item.MaterialId == id);
        return selected is null ? NotFound() : View(nameof(Materials), new MaterialSettingsPageModel(materials, selected, form));
    }
}
