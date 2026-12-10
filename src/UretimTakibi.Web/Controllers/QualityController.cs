using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.Quality)]
[Route("kalite")]
public sealed class QualityController(QualityService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await service.GetOverviewAsync(token));

    [HttpPost("sac-lot/{id:guid}/bloke-et")]
    public Task<IActionResult> Block(Guid id, QualityReasonForm form, CancellationToken token)
        => SaveAsync(() => service.BlockMaterialAsync(id, form.Reason, Actor(), token),
            "Sac lotu bloke edildi. Etkilenen parça lotları inceleme listesine alındı.");

    [HttpPost("parca-lot/{id:guid}/karar")]
    public Task<IActionResult> Decide(Guid id, QualityDecisionForm form, CancellationToken token)
        => SaveAsync(() => service.DecideAsync(id, form.Decision.GetValueOrDefault(), form.Reason, Actor(), token),
            "Kalite kararı kaydedildi.");

    private async Task<IActionResult> SaveAsync(Func<Task> change, string success)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "İşlemi tamamlamak için gerekli alanları doldur.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await change();
            TempData["Success"] = success;
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private string Actor() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
