using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.UretimPlanlamaYetki), Route("mrp")]
public sealed class MrpController(MrpService service, StockService stockService, ProductService productService) : Controller
{
    // --- MRP Runs ---

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken token)
        => View(await service.ListRunsAsync(token));

    [HttpPost("run")]
    public async Task<IActionResult> RunMrp(CancellationToken token)
    {
        await service.RunMrpAsync(User.Identity!.Name!, token);
        TempData["Success"] = "MRP hesaplaması tamamlandı.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("run/{id:guid}")]
    public async Task<IActionResult> RunDetails(Guid id, CancellationToken token)
    {
        var run = await service.GetRunAsync(id, token);
        if (run is null) return NotFound();
        return View(run);
    }

    // --- Production Orders ---

    [HttpGet("orders")]
    public async Task<IActionResult> ProductionOrders(CancellationToken token)
        => View(await service.ListProductionOrdersAsync(token));

    [HttpGet("orders/{id:guid}")]
    public async Task<IActionResult> ProductionOrderDetails(Guid id, CancellationToken token)
    {
        var order = await service.GetProductionOrderAsync(id, token);
        if (order is null) return NotFound();
        return View(order);
    }

    [HttpGet("orders/create")]
    public async Task<IActionResult> CreateProductionOrder(CancellationToken token)
    {
        await LoadProductionOrderLookups(token);
        return View(new ProductionOrderFormModel { PlannedStart = DateTime.Today, PlannedEnd = DateTime.Today.AddDays(7) });
    }

    [HttpPost("orders/create")]
    public async Task<IActionResult> CreateProductionOrder(ProductionOrderFormModel form, CancellationToken token)
    {
        try
        {
            await service.CreateProductionOrderAsync(
                new SaveProductionOrder(form.ProductId, form.SalesOrderId == Guid.Empty ? null : form.SalesOrderId,
                    form.PlannedQuantity, new DateTimeOffset(form.PlannedStart, TimeSpan.Zero),
                    new DateTimeOffset(form.PlannedEnd, TimeSpan.Zero), form.Notes),
                User.Identity!.Name!, token);
            TempData["Success"] = "Üretim emri oluşturuldu.";
            return RedirectToAction(nameof(ProductionOrders));
        }
        catch (ProductionRuleException ex) { ModelState.AddModelError("", ex.Message); }
        await LoadProductionOrderLookups(token);
        return View(form);
    }

    [HttpPost("orders/{id:guid}/release")]
    public async Task<IActionResult> ReleaseOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.ReleaseProductionOrderAsync(id, User.Identity!.Name!, token);
            TempData["Success"] = "Üretim emri serbest bırakıldı.";
        }
        catch (ProductionRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(ProductionOrderDetails), new { id });
    }

    [HttpPost("orders/{id:guid}/start")]
    public async Task<IActionResult> StartOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.StartProductionOrderAsync(id, token);
            TempData["Success"] = "Üretim emri başlatıldı.";
        }
        catch (ProductionRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(ProductionOrderDetails), new { id });
    }

    [HttpPost("orders/{id:guid}/complete")]
    public async Task<IActionResult> CompleteOrder(Guid id, decimal completedQuantity, Guid warehouseId, CancellationToken token)
    {
        try
        {
            await service.CompleteProductionOrderAsync(id, completedQuantity, warehouseId, User.Identity!.Name!, token);
            TempData["Success"] = "Üretim emri tamamlandı.";
        }
        catch (ProductionRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(ProductionOrderDetails), new { id });
    }

    [HttpPost("orders/{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.CancelProductionOrderAsync(id, token);
            TempData["Success"] = "Üretim emri iptal edildi.";
        }
        catch (ProductionRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(ProductionOrderDetails), new { id });
    }

    // --- Capacity ---

    [HttpGet("capacity")]
    public async Task<IActionResult> Capacity(Guid? lineId, CancellationToken token)
    {
        var from = DateOnly.FromDateTime(DateTime.Today);
        var to = from.AddDays(13);
        var slots = await service.ListCapacityAsync(lineId, from, to, token);
        ViewBag.From = from;
        ViewBag.To = to;
        return View(slots);
    }

    [HttpPost("capacity/init")]
    public async Task<IActionResult> InitCapacity(Guid lineId, DateTime fromDate, DateTime toDate, decimal dailyHours, CancellationToken token)
    {
        await service.InitializeCapacityAsync(lineId, DateOnly.FromDateTime(fromDate),
            DateOnly.FromDateTime(toDate), dailyHours, User.Identity!.Name!, token);
        TempData["Success"] = "Kapasite tanımlandı.";
        return RedirectToAction(nameof(Capacity));
    }

    private async Task LoadProductionOrderLookups(CancellationToken token)
    {
        ViewBag.Products = await productService.ListAsync(token: token);
        ViewBag.Warehouses = await stockService.ListWarehousesAsync(token: token);
    }
}

public sealed class ProductionOrderFormModel
{
    public Guid ProductId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public decimal PlannedQuantity { get; set; }
    public DateTime PlannedStart { get; set; }
    public DateTime PlannedEnd { get; set; }
    public string? Notes { get; set; }
}
