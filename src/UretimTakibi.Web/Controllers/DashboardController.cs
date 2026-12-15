using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.DashboardYetki), Route("dashboard")]
public sealed class DashboardController(DashboardService dashboardService) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var data = await dashboardService.GetDashboardAsync(token);
        return View(data);
    }
}
