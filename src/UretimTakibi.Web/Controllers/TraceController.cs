using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.TraceReaders)]
public sealed class TraceController(ProductionService service) : Controller
{
    [HttpGet("/izlenebilirlik")]
    public async Task<IActionResult> Index(string? lot, CancellationToken token)
    {
        ViewData["LotQuery"] = lot;
        if (string.IsNullOrWhiteSpace(lot)) return View();
        var trace = await service.TraceAsync(lot, token);
        if (trace is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            ViewData["SearchError"] = "Bu numarayla bir parça lotu bulunamadı.";
        }
        return View(trace);
    }

    [HttpGet("/api/izlenebilirlik/{lot}")]
    public async Task<ActionResult<TraceDetails>> Get(string lot, CancellationToken token)
    {
        var trace = await service.TraceAsync(lot, token);
        return trace is null ? NotFound() : Ok(trace);
    }
}
