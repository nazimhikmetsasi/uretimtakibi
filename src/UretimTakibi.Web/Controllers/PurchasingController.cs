using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.PurchasingUsers)]
[Route("satin-alma")]
public sealed class PurchasingController(PurchasingService service, CompanyService companyService, ProductService productService, StockService stockService) : Controller
{
    // --- Siparişler ---

    [HttpGet("siparisler")]
    public async Task<IActionResult> Orders(PurchaseOrderStatus? durum, CancellationToken token)
    {
        ViewBag.StatusFilter = durum;
        return View(await service.ListOrdersAsync(durum, token: token));
    }

    [HttpGet("siparisler/{id:guid}")]
    public async Task<IActionResult> OrderDetails(Guid id, CancellationToken token)
    {
        try
        {
            return View(await service.GetOrderAsync(id, token));
        }
        catch (ProductionRuleException) { return NotFound(); }
    }

    [HttpGet("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(CancellationToken token)
    {
        await LoadOrderLookups(token);
        return View("OrderEdit", new PurchaseOrderFormModel());
    }

    [HttpPost("siparisler/yeni")]
    public async Task<IActionResult> CreateOrder(PurchaseOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadOrderLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SavePurchaseOrderLine(l.ProductId, l.Quantity, l.UnitPrice, l.VatRate)).ToList();
            var id = await service.CreateOrderAsync(
                new SavePurchaseOrder(form.SupplierId, form.OrderDate, form.Notes, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Sipariş oluşturuldu.";
            return RedirectToAction(nameof(OrderDetails), new { id });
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
        try
        {
            var order = await service.GetOrderAsync(id, token);
            await LoadOrderLookups(token);
            return View("OrderEdit", PurchaseOrderFormModel.From(order));
        }
        catch (ProductionRuleException) { return NotFound(); }
    }

    [HttpPost("siparisler/{id:guid}/duzenle")]
    public async Task<IActionResult> EditOrder(Guid id, PurchaseOrderFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadOrderLookups(token); return View("OrderEdit", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SavePurchaseOrderLine(l.ProductId, l.Quantity, l.UnitPrice, l.VatRate)).ToList();
            await service.UpdateOrderAsync(id,
                new SavePurchaseOrder(form.SupplierId, form.OrderDate, form.Notes, lines), token);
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
    public async Task<IActionResult> ApproveOrder(Guid id, CancellationToken token)
    {
        try
        {
            await service.ApproveOrderAsync(id, User.Identity?.Name ?? "system", token);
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

    [HttpGet("siparisler/{id:guid}/pdf")]
    public async Task<IActionResult> OrderPdf(Guid id, CancellationToken token)
    {
        var order = await service.GetOrderAsync(id, token);
        var pdf = PurchaseOrderPdfGenerator.Generate(order);
        return File(pdf, "application/pdf", $"{order.OrderNo}.pdf");
    }

    // --- Mal Kabul ---

    [HttpGet("mal-kabul")]
    public async Task<IActionResult> Receipts(Guid? siparis, CancellationToken token)
    {
        ViewBag.OrderFilter = siparis;
        return View(await service.ListReceiptsAsync(siparis, token));
    }

    [HttpGet("mal-kabul/{id:guid}")]
    public async Task<IActionResult> ReceiptDetails(Guid id, CancellationToken token)
    {
        try
        {
            return View(await service.GetReceiptAsync(id, token));
        }
        catch (ProductionRuleException) { return NotFound(); }
    }

    [HttpGet("mal-kabul/yeni")]
    public async Task<IActionResult> CreateReceipt(Guid? siparis, CancellationToken token)
    {
        await LoadReceiptLookups(token);
        var form = new GoodsReceiptFormModel();
        if (siparis.HasValue)
        {
            form.PurchaseOrderId = siparis.Value;
            try
            {
                var order = await service.GetOrderAsync(siparis.Value, token);
                ViewBag.OrderDetail = order;
            }
            catch (ProductionRuleException) { }
        }
        return View("ReceiptCreate", form);
    }

    [HttpPost("mal-kabul/yeni")]
    public async Task<IActionResult> CreateReceipt(GoodsReceiptFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadReceiptLookups(token); return View("ReceiptCreate", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SaveGoodsReceiptLine(l.PurchaseOrderLineId == Guid.Empty ? null : l.PurchaseOrderLineId, l.ProductId, l.Quantity, l.UnitPrice)).ToList();
            var id = await service.CreateReceiptAsync(
                new SaveGoodsReceipt(form.PurchaseOrderId == Guid.Empty ? null : form.PurchaseOrderId,
                    form.WarehouseId, form.DocumentNo, form.QualityStatus, form.QualityNote, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Mal kabul oluşturuldu.";
            return RedirectToAction(nameof(ReceiptDetails), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadReceiptLookups(token);
            return View("ReceiptCreate", form);
        }
    }

    // --- Faturalar ---

    [HttpGet("faturalar")]
    public async Task<IActionResult> Invoices(InvoiceStatus? durum, CancellationToken token)
    {
        ViewBag.StatusFilter = durum;
        return View(await service.ListInvoicesAsync(durum, token));
    }

    [HttpGet("faturalar/{id:guid}")]
    public async Task<IActionResult> InvoiceDetails(Guid id, CancellationToken token)
    {
        try
        {
            return View(await service.GetInvoiceAsync(id, token));
        }
        catch (ProductionRuleException) { return NotFound(); }
    }

    [HttpGet("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(CancellationToken token)
    {
        await LoadInvoiceLookups(token);
        return View("InvoiceCreate", new PurchaseInvoiceFormModel());
    }

    [HttpPost("faturalar/yeni")]
    public async Task<IActionResult> CreateInvoice(PurchaseInvoiceFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) { await LoadInvoiceLookups(token); return View("InvoiceCreate", form); }
        try
        {
            var lines = form.Lines.Where(l => l.ProductId != Guid.Empty && l.Quantity > 0)
                .Select(l => new SavePurchaseInvoiceLine(l.ProductId, l.Quantity, l.UnitPrice, l.VatRate)).ToList();
            var id = await service.CreateInvoiceAsync(
                new SavePurchaseInvoice(form.SupplierId, form.PurchaseOrderId == Guid.Empty ? null : form.PurchaseOrderId,
                    form.GoodsReceiptId == Guid.Empty ? null : form.GoodsReceiptId,
                    form.InvoiceDate, form.DueDate, form.InvoiceNo, form.Notes, lines),
                User.Identity?.Name ?? "system", token);
            TempData["Success"] = "Fatura oluşturuldu.";
            return RedirectToAction(nameof(InvoiceDetails), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            await LoadInvoiceLookups(token);
            return View("InvoiceCreate", form);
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
        ViewBag.Suppliers = await companyService.ListAsync(typeFilter: CompanyType.Supplier, token: token);
        ViewBag.SuppliersAll = await companyService.ListAsync(typeFilter: CompanyType.Both, token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }

    private async Task LoadReceiptLookups(CancellationToken token)
    {
        ViewBag.Orders = await service.ListOrdersAsync(PurchaseOrderStatus.Approved, token: token);
        var partial = await service.ListOrdersAsync(PurchaseOrderStatus.PartiallyReceived, token: token);
        ViewBag.Orders = ((List<PurchaseOrderSummary>)ViewBag.Orders).Concat(partial).ToList();
        ViewBag.Warehouses = await stockService.ListWarehousesAsync(token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }

    private async Task LoadInvoiceLookups(CancellationToken token)
    {
        ViewBag.Suppliers = await companyService.ListAsync(typeFilter: CompanyType.Supplier, token: token);
        ViewBag.SuppliersAll = await companyService.ListAsync(typeFilter: CompanyType.Both, token: token);
        ViewBag.Products = await productService.ListAsync(token: token);
    }
}

public sealed class PurchaseOrderFormModel
{
    public Guid SupplierId { get; set; }
    public DateTimeOffset OrderDate { get; set; } = DateTimeOffset.UtcNow;
    public string? Notes { get; set; }
    public List<OrderLineFormModel> Lines { get; set; } = [new()];

    public static PurchaseOrderFormModel From(PurchaseOrderDetail d) => new()
    {
        SupplierId = d.SupplierId,
        OrderDate = d.OrderDate,
        Notes = d.Notes,
        Lines = d.Lines.Select(l => new OrderLineFormModel
        {
            ProductId = l.ProductId,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
            VatRate = l.VatRate
        }).ToList()
    };
}

public sealed class OrderLineFormModel
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; } = 0.20m;
}

public sealed class GoodsReceiptFormModel
{
    public Guid PurchaseOrderId { get; set; }
    public Guid WarehouseId { get; set; }
    public string? DocumentNo { get; set; }
    public QualityCheckStatus QualityStatus { get; set; } = QualityCheckStatus.Accepted;
    public string? QualityNote { get; set; }
    public List<ReceiptLineFormModel> Lines { get; set; } = [new()];
}

public sealed class ReceiptLineFormModel
{
    public Guid PurchaseOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class PurchaseInvoiceFormModel
{
    public Guid SupplierId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public DateTimeOffset InvoiceDate { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset DueDate { get; set; } = DateTimeOffset.UtcNow.AddDays(30);
    public string? Notes { get; set; }
    public List<InvoiceLineFormModel> Lines { get; set; } = [new()];
}

public sealed class InvoiceLineFormModel
{
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; } = 0.20m;
}
