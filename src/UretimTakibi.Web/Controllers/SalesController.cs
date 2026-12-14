using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.SalesUsers)]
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
        ViewBag.ProductionRoutes = detail.CanPlanProduction && detail.Lines.Any(line => line.CanPlanProduction && line.Production is null)
            ? await service.ListProductionRoutesAsync(ProductionActor(), token)
            : Array.Empty<SalesProductionRoute>();
        return View(detail);
    }

    [Authorize(Roles = ProductionRoles.Supervisor)]
    [HttpPost("siparisler/{id:guid}/kalemler/{lineId:guid}/is-emri")]
    public async Task<IActionResult> PlanProduction(Guid id, Guid lineId, [FromForm] string? route, CancellationToken token)
    {
        var parts = route?.Split('/');
        if (parts is not { Length: 2 } || !Guid.TryParseExact(parts[0], "D", out var productionLineId)
            || !Guid.TryParseExact(parts[1], "D", out var shiftId))
        {
            TempData["Error"] = "Hat ve vardiya seç.";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }

        try
        {
            var workOrder = await service.PlanProductionAsync(new(id, lineId, productionLineId, shiftId, ProductionActor()), token);
            TempData["Success"] = $"İş emri {workOrder.Number} siparişe bağlandı.";
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(OrderDetails), new { id });
    }

    private ProductionActor ProductionActor() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",
        User.IsInRole(ProductionRoles.Operator),
        User.IsInRole(ProductionRoles.Supervisor));

    [HttpGet("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(CancellationToken token)
    {
        await LoadCustomerAndProductLookups(token);
        return View("OrderEdit", new SalesOrderFormModel());
    }

    [HttpPost("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(SalesOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadCustomerAndProductLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines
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
            await LoadCustomerAndProductLookups(token);
            return View("OrderEdit", form);
        }
    }

    [HttpGet("siparisler/{id:guid}/duzenle")]
    public async Task<IActionResult> EditOrder(Guid id, CancellationToken token)
    {
        var detail = await service.GetOrderAsync(id, token);
        if (detail is null) return NotFound();
        await LoadCustomerAndProductLookups(token);
        return View("OrderEdit", new SalesOrderFormModel
        {
            CustomerId = detail.CustomerId,
            OrderDate = detail.OrderDate,
            RequestedDeliveryDate = detail.RequestedDeliveryDate,
            Notes = detail.Notes,
            Lines = detail.Lines.Select(l => new SalesOrderLineFormModel
            {
                ProductId = l.ProductId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountRate = l.DiscountRate,
                VatRate = l.VatRate
            }).ToList()
        });
    }

    [HttpPost("siparisler/{id:guid}/duzenle")]
    public async Task<IActionResult> EditOrder(Guid id, SalesOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadCustomerAndProductLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines
                .Select(l => new SaveSalesOrderLine(l.ProductId, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate)).ToList();
            await service.UpdateOrderAsync(id,
                new SaveSalesOrder(form.CustomerId, form.OrderDate, form.RequestedDeliveryDate, form.Notes, lines), token);
            TempData["Success"] = "Sipariş güncellendi.";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadCustomerAndProductLookups(token);
            return View("OrderEdit", form);
        }
    }

    [HttpPost("siparisler/{id:guid}/onayla")]
    [Authorize(Roles = ProductionRoles.Supervisor)]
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
        var model = new ShipmentFormModel
        {
            PlanRequestId = Guid.NewGuid(),
            PlannedFor = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
                TimeProvider.System.GetUtcNow(), ShiftSchedulingService.TimeZone).DateTime)
        };
        if (siparisId.HasValue)
        {
            model.SalesOrderId = siparisId.Value;
            var order = await service.GetOrderAsync(siparisId.Value, token);
            if (order is null || order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped))
                return NotFound();
            model.Lines = order.Lines.Where(l => l.UnplannedQuantity > 0)
                .Select(l => new ShipmentLineFormModel
                {
                    SalesOrderLineId = l.Id,
                    ProductId = l.ProductId,
                    Quantity = l.UnplannedQuantity
                }).ToList();
        }
        return View(model);
    }

    [HttpPost("sevkiyat/yeni")]
    public async Task<IActionResult> CreateShipment(ShipmentFormModel form, CancellationToken token)
    {
        if (form.PlannedFor is null)
            ModelState.AddModelError(nameof(form.PlannedFor), "Planlanan sevk tarihini girin.");
        if (!ModelState.IsValid || form.PlannedFor is not { } plannedFor)
        {
            await LoadShipmentLookups(token);
            return View(form);
        }
        try
        {
            var lines = form.Lines.Where(l => l.Quantity != 0)
                .Select(l => new SaveShipmentLine(l.SalesOrderLineId, l.ProductId, l.Quantity)).ToList();
            var input = new SaveShipment(form.SalesOrderId, form.WarehouseId, form.DocumentNo, form.Notes, lines);
            var shipment = await service.PlanShipmentAsync(new(input, plannedFor, form.PlanRequestId),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Sevk planı kaydedildi.";
            return RedirectToAction(nameof(ShipmentDetails), new { id = shipment.Id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadShipmentLookups(token);
            return View(form);
        }
    }

    [HttpPost("sevkiyat/{id:guid}/onayla")]
    public Task<IActionResult> DispatchShipment(Guid id, CancellationToken token) =>
        ChangeShipmentAsync(id, "Sevkiyat onaylandı.", actor => service.DispatchShipmentAsync(id, actor, token));

    [HttpPost("sevkiyat/{id:guid}/iptal")]
    public Task<IActionResult> CancelShipment(Guid id, CancellationToken token) =>
        ChangeShipmentAsync(id, "Sevk planı iptal edildi.", actor => service.CancelShipmentAsync(id, actor, token));

    [HttpGet("sevkiyat/{id:guid}/irsaliye")]
    public async Task<IActionResult> ShipmentPdf(Guid id, CancellationToken token)
    {
        var document = await service.GetShipmentDocumentAsync(id, token);
        if (document is null) return NotFound();

        return File(ShipmentPdfGenerator.Generate(document), "application/pdf", $"{document.Shipment.ShipmentNo}-irsaliye.pdf");
    }

    private async Task<IActionResult> ChangeShipmentAsync(Guid id, string success, Func<string, Task> change)
    {
        try
        {
            await change(User.Identity?.Name ?? "system");
            TempData["Success"] = success;
        }
        catch (ProductionRuleException error) when (error.Error == ProductionError.NotFound)
        {
            return NotFound();
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
        }

        return RedirectToAction(nameof(ShipmentDetails), new { id });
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

    [HttpGet("faturalar/{id:guid}/ubl-tr-taslak")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> InvoiceUblDraft(Guid id, [FromServices] IOptions<UblInvoiceParty> issuer, CancellationToken token)
    {
        try
        {
            var xml = await service.ExportUblInvoiceDraftAsync(id, issuer.Value, token);
            return xml is null ? NotFound() : File(xml, "application/xml", $"ubl-tr-taslak-{id:D}.xml");
        }
        catch (ProductionRuleException error)
        {
            TempData["Error"] = error.Message;
            return RedirectToAction(nameof(InvoiceDetails), new { id });
        }
    }

    [HttpGet("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(Guid? siparisId, Guid? sevkiyatId, CancellationToken token)
    {
        await LoadCustomerAndProductLookups(token);
        var form = new SalesInvoiceFormModel();
        var shipment = sevkiyatId is { } shipmentId ? await service.GetShipmentAsync(shipmentId, token) : null;
        if (sevkiyatId.HasValue && shipment is not { Status: ShipmentStatus.Shipped })
            return NotFound();

        var orderId = shipment?.SalesOrderId ?? siparisId;
        if (orderId is { } id)
        {
            var order = await service.GetOrderAsync(id, token);
            if (order is null)
                return NotFound();
            form.CustomerId = order.CustomerId;
            form.SalesOrderId = order.Id;
            form.ShipmentId = shipment?.Id;
            ViewBag.LinkedOrder = order.OrderNo;
            ViewBag.LinkedShipment = shipment?.ShipmentNo;
            var shipped = shipment?.Lines.ToDictionary(line => line.SalesOrderLineId, line => line.Quantity);
            form.Lines = order.Lines.Select(line => new SalesInvoiceLineFormModel
            {
                ProductId = line.ProductId,
                Quantity = shipped?.GetValueOrDefault(line.Id) ?? line.Quantity,
                UnitPrice = line.UnitPrice,
                DiscountRate = line.DiscountRate,
                VatRate = line.VatRate
            }).Where(line => line.Quantity > 0).ToList();
        }
        return View(form);
    }

    [HttpPost("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(SalesInvoiceFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadCustomerAndProductLookups(token); return View(form); }
        try
        {
            var lines = form.Lines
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
            await LoadCustomerAndProductLookups(token);
            return View(form);
        }
    }

    [HttpPost("faturalar/{id:guid}/onayla")]
    [Authorize(Roles = ProductionRoles.Supervisor)]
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

    private async Task LoadCustomerAndProductLookups(CancellationToken token)
    {
        var companies = await companyService.ListAsync(token: token);
        ViewBag.Customers = companies.Where(company => company.IsActive
            && company.Type is CompanyType.Customer or CompanyType.Both).ToArray();
        ViewBag.Products = await productService.ListAsync(typeFilter: ProductType.Finished, token: token);
    }

    private async Task LoadShipmentLookups(CancellationToken token)
    {
        var orders = await service.ListOrdersAsync(token: token);
        ViewBag.Orders = orders.Where(order => order.Status is SalesOrderStatus.Confirmed
            or SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped).ToArray();
        ViewBag.Warehouses = await stockService.ListWarehousesAsync(token: token);
        ViewBag.Products = await productService.ListAsync(typeFilter: ProductType.Finished, token: token);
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
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal Quantity { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal UnitPrice { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal DiscountRate { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal VatRate { get; set; } = 0.20m;
}

public sealed class ShipmentFormModel
{
    public Guid SalesOrderId { get; set; }
    public Guid PlanRequestId { get; set; }
    public DateOnly? PlannedFor { get; set; }
    public Guid WarehouseId { get; set; }
    public string? DocumentNo { get; set; }
    public string? Notes { get; set; }
    public List<ShipmentLineFormModel> Lines { get; set; } = [new()];
}

public sealed class ShipmentLineFormModel
{
    public Guid SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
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
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal Quantity { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal UnitPrice { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal DiscountRate { get; set; }
    [ModelBinder(BinderType = typeof(SalesDecimalModelBinder))]
    public decimal VatRate { get; set; } = 0.20m;
}

public sealed class SalesDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value = context.ValueProvider.GetValue(context.ModelName);
        if (value == ValueProviderResult.None)
            return Task.CompletedTask;

        context.ModelState.SetModelValue(context.ModelName, value);
        if (decimal.TryParse(value.FirstValue, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var number))
            context.Result = ModelBindingResult.Success(number);
        else
            context.ModelState.TryAddModelError(context.ModelName, "Geçerli bir sayı girin.");

        return Task.CompletedTask;
    }
}
