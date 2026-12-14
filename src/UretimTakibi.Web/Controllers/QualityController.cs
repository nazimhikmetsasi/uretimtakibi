using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.Quality)]
[Route("kalite")]
public sealed class QualityController(QualityService service, ProductionService production, QualityImpactService impact) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await service.GetOverviewAsync(token));

    [HttpGet("sac-lot/{id:guid}/etki")]
    public async Task<IActionResult> Impact(Guid id, CancellationToken token) =>
        await impact.GetAsync(id, token) is { } report ? View(report) : NotFound();

    [HttpPost("sac-lot/{id:guid}/bloke-et")]
    public Task<IActionResult> Block(Guid id, QualityReasonForm form, CancellationToken token)
        => SaveAsync(() => service.BlockMaterialAsync(id, form.Reason, Actor(), token),
            "Sac lotu bloke edildi. Etkilenen parça lotları inceleme listesine alındı.");

    [HttpPost("parca-lot/{id:guid}/karar")]
    public Task<IActionResult> Decide(Guid id, QualityDecisionForm form, CancellationToken token)
        => SaveAsync(() => service.DecideAsync(id, form.Decision.GetValueOrDefault(), form.Reason, Actor(), token),
            "Kalite kararı kaydedildi.");

    [HttpPost("is-emri/{orderId:guid}/parca-lot/{lotId:guid}/bloke-et")]
    public Task<IActionResult> BlockPart(Guid orderId, Guid lotId, QualityReasonForm form, CancellationToken token)
        => SaveAsync(() => production.BlockPartLotAsync(new(orderId, lotId, form.Reason, Actor()), token),
            "Parça lotu karantinaya alındı.", orderId);

    [HttpPost("is-emri/{orderId:guid}/bildirim/{reportId:guid}/iskarta")]
    public Task<IActionResult> ConfirmScrap(Guid orderId, Guid reportId, QualityScrapForm form, CancellationToken token)
        => SaveAsync(() => production.ConfirmQualityScrapAsync(new(orderId, reportId, form.ExpectedVersion.GetValueOrDefault(),
                form.RequestId, form.Quantity.GetValueOrDefault(), form.Reason, Actor()), token),
            "Kesin ıskarta kaydedildi.", orderId);

    private async Task<IActionResult> SaveAsync(Func<Task> change, string success, Guid? orderId = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "İşlemi tamamlamak için gerekli alanları doldur.";
            return BackToPage(orderId);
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

        return BackToPage(orderId);
    }

    private IActionResult BackToPage(Guid? orderId) => orderId is { } id
        ? RedirectToAction("Details", "Orders", new { id })
        : RedirectToAction(nameof(Index));

    private string Actor() => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
