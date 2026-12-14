using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.StockUsers)]
[Route("stok")]
public sealed class StockController(StockService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Balances(Guid? depo, Guid? urun, bool? minAlti, CancellationToken token)
    {
        ViewBag.WarehouseFilter = depo;
        ViewBag.ProductFilter = urun;
        ViewBag.BelowMin = minAlti == true;
        ViewBag.Warehouses = await service.ListWarehousesAsync(token: token);
        return View(await service.GetBalancesAsync(depo, urun, minAlti == true, token));
    }

    [HttpGet("hareketler")]
    public async Task<IActionResult> Movements(Guid? depo, Guid? urun, CancellationToken token)
    {
        ViewBag.WarehouseFilter = depo;
        ViewBag.ProductFilter = urun;
        ViewBag.Warehouses = await service.ListWarehousesAsync(token: token);
        return View(await service.ListMovementsAsync(depo, urun, token: token));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("hareketler/yeni")]
    public async Task<IActionResult> CreateMovement(StockMovementFormModel form, CancellationToken token)
    {
        try
        {
            await service.CreateMovementAsync(form.ToSave(), User.Identity?.Name ?? "sistem", token);
            TempData["Success"] = "Stok hareketi oluşturuldu.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Movements));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("transfer")]
    public async Task<IActionResult> Transfer(TransferFormModel form, CancellationToken token)
    {
        try
        {
            await service.CreateTransferAsync(form.ToSave(), User.Identity?.Name ?? "sistem", token);
            TempData["Success"] = "Transfer tamamlandı.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Movements));
    }

    [HttpGet("bekleyen")]
    public async Task<IActionResult> Pending(CancellationToken token)
    {
        return View(await service.ListPendingAsync(PendingMovementStatus.Pending, token));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("bekleyen/{id:guid}/onayla")]
    public async Task<IActionResult> Approve(Guid id, decimal? miktar, CancellationToken token)
    {
        try
        {
            await service.ApprovePendingAsync(id, User.Identity?.Name ?? "sistem", miktar, token);
            TempData["Success"] = "Hareket onaylandı.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Pending));
    }

    [Authorize(Roles = ProductionRoles.StockEditors)]
    [HttpPost("bekleyen/{id:guid}/reddet")]
    public async Task<IActionResult> Reject(Guid id, string? sebep, CancellationToken token)
    {
        try
        {
            await service.RejectPendingAsync(id, User.Identity?.Name ?? "sistem", sebep, token);
            TempData["Success"] = "Hareket reddedildi.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }
        return RedirectToAction(nameof(Pending));
    }
}

public sealed class StockMovementFormModel
{
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public StockMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? DocumentNo { get; set; }
    public string? Notes { get; set; }

    public SaveStockMovement ToSave() => new(WarehouseId, ProductId, Type, Quantity, UnitPrice, DocumentNo, null, null, Notes);
}

public sealed class TransferFormModel
{
    public Guid SourceWarehouseId { get; set; }
    public Guid TargetWarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public string? DocumentNo { get; set; }
    public string? Notes { get; set; }

    public SaveTransfer ToSave() => new(SourceWarehouseId, TargetWarehouseId, ProductId, Quantity, DocumentNo, Notes);
}
