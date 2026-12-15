using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.SatisYetki)]
[Route("satis")]
public sealed class SalesController(SalesService service, CompanyService companyService, ProductService productService, StockService stockService) : Controller
{
    // --- Siparişler ---

    [HttpGet("siparisler")]
    public async Task<IActionResult> Orders(SalesOrderStatus? durum, CancellationToken token)
    {
        ViewBag.StatusFilter = durum;
        return View(await service.ListOrdersAsync(durum, token: token));
    }

    [HttpGet("siparisler/{id:guid}")]
    public async Task<IActionResult> OrderDetails(Guid id, CancellationToken token)
    {
        var detail = await service.GetOrderAsync(id, token);
        if (detail is null) return NotFound();
        return View(detail);
    }

    [HttpGet("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(CancellationToken token)
    {
        await LoadOrderLookups(token);
        return View("OrderEdit", new SalesOrderFormModel());
    }

    [HttpPost("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(SalesOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadOrderLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SaveSalesOrderLine(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate)).ToList();
            var order = await service.CreateOrderAsync(
                new SaveSalesOrder(form.CustomerId, form.OrderDate, form.RequestedDeliveryDate, form.Notes, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Sipariş oluşturuldu.";
            return RedirectToAction(nameof(OrderDetails), new { id = order.Id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadOrderLookups(token);
            return View("OrderEdit", form);
        }
    }

    [HttpGet("siparisler/{id:guid}/duzenle")]
    public async Task<IActionResult> EditOrder(Guid id, CancellationToken token)
    {
        var detail = await service.GetOrderAsync(id, token);
        if (detail is null) return NotFound();
        await LoadOrderLookups(token);
        return View("OrderEdit", new SalesOrderFormModel
        {
            CustomerId = detail.CustomerId,
            OrderDate = detail.OrderDate,
            RequestedDeliveryDate = detail.RequestedDeliveryDate,
            Notes = detail.Notes,
            Lines = detail.Lines.Select(l => new SalesOrderLineFormModel
            {
                ProductId = l.ProductId, Quantity = l.Quantity, UnitPrice = l.UnitPrice,
                DiscountRate = l.DiscountRate, VatRate = l.VatRate
            }).ToList()
        });
    }

    [HttpPost("siparisler/{id:guid}/duzenle")]
    public async Task<IActionResult> EditOrder(Guid id, SalesOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadOrderLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SaveSalesOrderLine(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate)).ToList();
            await service.UpdateOrderAsync(id,
                new SaveSalesOrder(form.CustomerId, form.OrderDate, form.RequestedDeliveryDate, form.Notes, lines), token);
            TempData["Success"] = "Sipariş güncellendi.";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadOrderLookups(token);
            return View("OrderEdit", form);
        }
    }

    [HttpPost("siparisler/{id:guid}/onayla")]
    public async Task<IActionResult> ConfirmOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.ConfirmOrderAsync(id, User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Sipariş onaylandı.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(OrderDetails), new { id });
    }

    [HttpPost("siparisler/{id:guid}/iptal")]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.CancelOrderAsync(id, token);
            TempData["Success"] = "Sipariş iptal edildi.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(OrderDetails), new { id });
    }

    // --- Sevkiyat ---

    [HttpGet("sevkiyat")]
    public async Task<IActionResult> Shipments(CancellationToken token) =>
        View(await service.ListShipmentsAsync(token: token));

    [HttpGet("sevkiyat/{id:guid}")]
    public async Task<IActionResult> ShipmentDetails(Guid id, CancellationToken token)
    {
        var detail = await service.GetShipmentAsync(id, token);
        if (detail is null) return NotFound();
        return View(detail);
    }

    [HttpGet("sevkiyat/yeni")]
    public async Task<IActionResult> CreateShipment(Guid? siparisId, CancellationToken token)
    {
        await LoadShipmentLookups(token);
        var model = new ShipmentFormModel();
        if (siparisId.HasValue)
        {
            model.SalesOrderId = siparisId.Value;
            var order = await service.GetOrderAsync(siparisId.Value, token);
            if (order is not null)
            {
                model.Lines = order.Lines.Where(l => l.ShippedQuantity < l.Quantity)
                    .Select(l => new ShipmentLineFormModel
                    {
                        SalesOrderLineId = l.Id, ProductId = l.ProductId, Quantity = l.Quantity - l.ShippedQuantity
                    }).ToList();
            }
        }
        return View(model);
    }

    [HttpPost("sevkiyat/yeni")]
    public async Task<IActionResult> CreateShipment(ShipmentFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadShipmentLookups(token); return View(form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SaveShipmentLine(l.SalesOrderLineId, l.ProductId, l.Quantity)).ToList();
            var shipment = await service.CreateShipmentAsync(
                new SaveShipment(form.SalesOrderId, form.WarehouseId, form.DocumentNo, form.Notes, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Sevkiyat oluşturuldu.";
            return RedirectToAction(nameof(ShipmentDetails), new { id = shipment.Id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadShipmentLookups(token);
            return View(form);
        }
    }

    // --- Faturalar ---

    [HttpGet("faturalar")]
    public async Task<IActionResult> Invoices(InvoiceStatus? durum, CancellationToken token)
    {
        ViewBag.StatusFilter = durum;
        return View(await service.ListInvoicesAsync(durum, token: token));
    }

    [HttpGet("faturalar/{id:guid}")]
    public async Task<IActionResult> InvoiceDetails(Guid id, CancellationToken token)
    {
        var detail = await service.GetInvoiceAsync(id, token);
        if (detail is null) return NotFound();
        return View(detail);
    }

    [HttpGet("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(CancellationToken token)
    {
        await LoadInvoiceLookups(token);
        return View(new SalesInvoiceFormModel());
    }

    [HttpPost("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(SalesInvoiceFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadInvoiceLookups(token); return View(form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SaveSalesInvoiceLine(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate)).ToList();
            var invoice = await service.CreateInvoiceAsync(
                new SaveSalesInvoice(form.CustomerId, form.SalesOrderId, form.ShipmentId,
                    form.InvoiceDate, form.DueDate, form.InvoiceNo, form.Notes, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Fatura oluşturuldu.";
            return RedirectToAction(nameof(InvoiceDetails), new { id = invoice.Id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadInvoiceLookups(token);
            return View(form);
        }
    }

    [HttpPost("faturalar/{id:guid}/onayla")]
    public async Task<IActionResult> ApproveInvoice(Guid id, CancellationToken token)
    {
        try
        {
            await service.ApproveInvoiceAsync(id, token);
            TempData["Success"] = "Fatura onaylandı.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(InvoiceDetails), new { id });
    }

    // --- Helpers ---

    private async Task LoadOrderLookups(CancellationToken token)
    {
        ViewBag.Customers = await companyService.ListAsync(typeFilter: CompanyType.Customer, token: token);
        ViewBag.CustomersAll = await companyService.ListAsync(typeFilter: CompanyType.Both, token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }

    private async Task LoadShipmentLookups(CancellationToken token)
    {
        ViewBag.Orders = await service.ListOrdersAsync(token: token);
        ViewBag.Warehouses = await stockService.ListWarehousesAsync(token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }

    private async Task LoadInvoiceLookups(CancellationToken token)
    {
        ViewBag.Customers = await companyService.ListAsync(typeFilter: CompanyType.Customer, token: token);
        ViewBag.CustomersAll = await companyService.ListAsync(typeFilter: CompanyType.Both, token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }
}

// --- Form Models ---
public sealed class SalesOrderFormModel
{
    public Guid CustomerId { get; set; }
    public DateTimeOffset OrderDate { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RequestedDeliveryDate { get; set; }
    public string? Notes { get; set; }
    public List<SalesOrderLineFormModel> Lines { get; set; } = [new()];
}

public sealed class SalesOrderLineFormModel
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountRate { get; set; }
    public decimal VatRate { get; set; } = 0.20m;
}

public sealed class ShipmentFormModel
{
    public Guid SalesOrderId { get; set; }
    public Guid? PlanRequestId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateOnly? PlannedFor { get; set; }
    public string? DocumentNo { get; set; }
    public string? Notes { get; set; }
    public List<ShipmentLineFormModel> Lines { get; set; } = [new()];
}

public sealed class ShipmentLineFormModel
{
    public Guid SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? PartLotId { get; set; }
    public decimal Quantity { get; set; }
}

public sealed class SalesInvoiceFormModel
{
    public Guid CustomerId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public Guid? ShipmentId { get; set; }
    public DateTimeOffset InvoiceDate { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset DueDate { get; set; } = DateTimeOffset.UtcNow.AddDays(30);
    public string InvoiceNo { get; set; } = "";
    public string? Notes { get; set; }
    public List<SalesInvoiceLineFormModel> Lines { get; set; } = [new()];
}

public sealed class SalesInvoiceLineFormModel
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountRate { get; set; }
    public decimal VatRate { get; set; } = 0.20m;
}
