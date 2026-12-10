using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.ProductionEditors)]
[Route("vardiyalar")]
public sealed class ShiftsController(ShiftSchedulingService service, ShiftOeeService oee) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(Guid? lineId, DateOnly? date, CancellationToken token)
    {
        if (!ModelState.IsValid) return BadRequest("Hat veya tarih geçersiz.");
        var actor = Actor();
        try
        {
            return View(new ShiftSchedulePage(await service.GetAsync(lineId, date, actor, token), actor.IsOperator));
        }
        catch (ProductionRuleException error)
        {
            return error.Error == ProductionError.NotFound ? NotFound() : BadRequest(error.Message);
        }
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpGet("{lineId:guid}/{shiftId:guid}/oee")]
    public async Task<IActionResult> Oee(Guid lineId, Guid shiftId, CancellationToken token)
    {
        var report = await oee.GetAsync(lineId, shiftId, token);
        return report is null ? NotFound() : View(new ShiftOeePage(report));
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{lineId:guid}/sablon")]
    public Task<IActionResult> CreateTemplate(Guid lineId, DateOnly? date, ShiftTemplateForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.StartsAtLocal is not { } start || form.DurationMinutes is not { } duration
            || ReadBreaks(form.Breaks) is not { } breaks)
            return Task.FromResult(Invalid(lineId, date, "Şablon bilgilerini ve molaların iki ucunu doldur."));
        return SaveAsync(lineId, date, () => service.CreateTemplateAsync(lineId, form.Name, start, duration, breaks, Actor(), token),
            "Vardiya şablonu kaydedildi.");
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{lineId:guid}/ac")]
    public Task<IActionResult> Open(Guid lineId, OpenShiftForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.ShiftDate is not { } day || form.TemplateId == Guid.Empty)
            return Task.FromResult(Invalid(lineId, form.ShiftDate, "Vardiya tarihini ve şablonunu seç."));
        return SaveAsync(lineId, day, () => service.OpenAsync(lineId, form.TemplateId, day, form.ExistingShiftId, Actor(), token),
            "Vardiya planı oluşturuldu.");
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{lineId:guid}/{shiftId:guid}/duzelt")]
    public Task<IActionResult> Revise(Guid lineId, Guid shiftId, DateOnly? date, ShiftPlanForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.ExpectedVersion is not { } version || form.StartsAtLocal is not { } start
            || form.EndsAtLocal is not { } end || ReadBreaks(form.Breaks) is not { } breaks)
            return Task.FromResult(Invalid(lineId, date, "Saatleri, gerekçeyi ve molaların iki ucunu doldur."));
        return SaveAsync(lineId, date, () => service.ReviseAsync(lineId, shiftId, version,
                ProductionLocalTime.ToUtc(start), ProductionLocalTime.ToUtc(end), breaks, form.Reason, Actor(), token),
            "Plan düzeltmesi kaydedildi.", DateOnly.FromDateTime(start));
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("{lineId:guid}/{shiftId:guid}/kapat")]
    public Task<IActionResult> Close(Guid lineId, Guid shiftId, DateOnly? date, int expectedVersion, CancellationToken token)
        => SaveAsync(lineId, date, () => service.CloseAsync(lineId, shiftId, expectedVersion, Actor(), token), "Vardiya kapatıldı.");

    [Authorize(Roles = ProductionRoles.Operator)]
    [HttpPost("{lineId:guid}/durus/baslat")]
    public Task<IActionResult> StartDowntime(Guid lineId, DateOnly? date, StartDowntimeForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.Cause is not { } cause)
            return Task.FromResult(Invalid(lineId, date, "Duruş nedenini seç."));
        return SaveAsync(lineId, date, () => service.StartDowntimeAsync(lineId, form.RequestId, cause, form.Detail, Actor(), token),
            "Duruş başlatıldı.");
    }

    [Authorize(Roles = ProductionRoles.Operator)]
    [HttpPost("{lineId:guid}/durus/{id:guid}/bitir")]
    public Task<IActionResult> StopDowntime(Guid lineId, Guid id, DateOnly? date, CancellationToken token)
        => SaveAsync(lineId, date, () => service.StopDowntimeAsync(lineId, id, Actor(), token), "Duruş bitirildi.");

    [Authorize(Roles = ProductionRoles.Operator)]
    [HttpPost("{lineId:guid}/durus/eksik-kayit")]
    public Task<IActionResult> RecordMissingDowntime(Guid lineId, DateOnly? date, MissingDowntimeForm form, CancellationToken token)
    {
        if (!ModelState.IsValid || form.Cause is not { } cause || form.StartsAtLocal is not { } start || form.EndsAtLocal is not { } end)
            return Task.FromResult(Invalid(lineId, date, "Duruş saatlerini, nedenini ve geç kayıt gerekçesini doldur."));
        return SaveAsync(lineId, date, () => service.RecordMissingDowntimeAsync(lineId, form.RequestId,
                ProductionLocalTime.ToUtc(start), ProductionLocalTime.ToUtc(end), cause, form.Detail, form.Reason, Actor(), token),
            "Eksik duruş kaydı eklendi.", DateOnly.FromDateTime(start));
    }

    private async Task<IActionResult> SaveAsync(Guid lineId, DateOnly? date, Func<Task<Guid>> change, string message,
        DateOnly? successDate = null)
    {
        if (!ModelState.IsValid) return Invalid(lineId, date, "İşlem bilgilerini kontrol et.");
        try
        {
            await change();
            TempData["Success"] = message;
            return RedirectToAction(nameof(Index), new { lineId, date = DateQuery(successDate ?? date) });
        }
        catch (ProductionRuleException error) when (error.Error == ProductionError.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, error.Message);
        }
        catch (ProductionRuleException error)
        {
            return Invalid(lineId, date, error.Message);
        }
    }

    private IActionResult Invalid(Guid lineId, DateOnly? date, string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index), new { lineId, date = DateQuery(date) });
    }

    private static BreakMinutes[]? ReadBreaks(IEnumerable<ShiftBreakForm> forms)
    {
        var filled = forms.Where(item => item.FromMinute is not null || item.ToMinute is not null).ToArray();
        return filled.Any(item => item.FromMinute is null || item.ToMinute is null) ? null
            : filled.Select(item => new BreakMinutes(item.FromMinute.GetValueOrDefault(), item.ToMinute.GetValueOrDefault())).ToArray();
    }

    private static string? DateQuery(DateOnly? date) => date is { } day ? ShiftSchedulePage.DateInput(day) : null;

    private ProductionActor Actor() => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        User.IsInRole(ProductionRoles.Operator), User.IsInRole(ProductionRoles.Supervisor));
}
