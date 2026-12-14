using System.Xml.Linq;
using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class SalesServiceTests
{
    private readonly InMemorySalesRepository _repo = new();
    private readonly StockService _stockService;
    private readonly SalesService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public SalesServiceTests()
    {
        var stockRepo = new InMemoryStockRepository();
        _stockService = new StockService(stockRepo, TimeProvider.System);
        _service = new SalesService(_repo, _stockService, TimeProvider.System);
        _repo.SeedCustomer();
        _repo.SeedProduct();
        _repo.SeedWarehouse();
        _repo.SeedStockRepo(stockRepo);
        stockRepo.AddBalanceAsync(new StockBalance
        {
            Id = Guid.NewGuid(),
            WarehouseId = _repo.WarehouseId,
            ProductId = _repo.ProductId,
            Quantity = 10000m
        }, Token).GetAwaiter().GetResult();
    }

    private SaveSalesOrder MakeOrder(List<SaveSalesOrderLine>? lines = null) => new(
        _repo.CustomerId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(14), "Test sipariş",
        lines ?? [new(_repo.ProductId, 100, 50m, 0m, 0.20m)]);

    // --- Sipariş ---

    [Fact]
    public async Task CreateOrderAndGet()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(SalesOrderStatus.Quote, detail.Status);
        Assert.Single(detail.Lines);
        Assert.StartsWith("SO-", detail.OrderNo);
    }

    [Fact]
    public async Task EmptyLinesThrows()
    {
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(MakeOrder([]), "user1", Token));
    }

    [Fact]
    public async Task SupplierOnlyThrows()
    {
        _repo.SeedSupplierOnly();
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(new(_repo.SupplierOnlyId, DateTimeOffset.UtcNow, null, null,
                [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token));
    }

    [Fact]
    public async Task ConfirmOrder()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(SalesOrderStatus.Confirmed, detail.Status);
    }

    [Fact]
    public async Task SelfConfirmThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ConfirmOrderAsync(order.Id, "user1", Token));
    }

    [Fact]
    public async Task EditNonQuoteThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.UpdateOrderAsync(order.Id, MakeOrder(), Token));
    }

    [Fact]
    public async Task CancelShippedOrderThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 100)]), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CancelOrderAsync(order.Id, Token));
    }

    // --- Sevkiyat ---

    [Fact]
    public async Task ShipmentCreatesStockExit()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        var shipment = await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, "İRS-001", null,
            [new(detail.Lines[0].Id, _repo.ProductId, 50)]), "user1", Token);
        Assert.NotEqual(Guid.Empty, shipment.Id);
        var movement = Assert.Single(await _stockService.ListMovementsAsync(token: Token));
        Assert.Equal(StockMovementType.SaleOut, movement.Type);
        Assert.Equal(50m, movement.Quantity);
        var balance = Assert.Single(await _stockService.GetBalancesAsync(token: Token));
        Assert.Equal(9950m, balance.Quantity);
    }

    [Fact]
    public async Task PartialShipmentUpdatesStatus()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 50)]), "user1", Token);
        var updated = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(updated);
        Assert.Equal(SalesOrderStatus.PartiallyShipped, updated.Status);
    }

    [Fact]
    public async Task FullShipmentCompletesOrder()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 100)]), "user1", Token);
        var updated = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(updated);
        Assert.Equal(SalesOrderStatus.Shipped, updated.Status);
    }

    [Fact]
    public async Task ShipmentOnQuoteThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
                [new(Guid.Empty, _repo.ProductId, 10)]), "user1", Token));
    }

    [Fact]
    public async Task PlanReservesOrderQuantityAndDispatchPostsStockOnlyOnce()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var lineId = order.Lines[0].Id;
        var input = new SaveShipment(order.Id, _repo.WarehouseId, "IRS-PLAN", null, [new(lineId, _repo.ProductId, 60)]);
        var plannedFor = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var plan = new PlanShipment(input, plannedFor, Guid.NewGuid());

        var first = await _service.PlanShipmentAsync(plan, "sales", Token);
        var replay = await _service.PlanShipmentAsync(plan, "sales", Token);
        Assert.Equal(first.Id, replay.Id);
        var conflict = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.PlanShipmentAsync(
            plan with { Shipment = input with { Notes = "Değiştirildi" } }, "sales", Token));
        Assert.Equal(ProductionError.Conflict, conflict.Error);
        Assert.Equal(ShipmentStatus.Planned, first.Status);
        Assert.Null(await _service.GetShipmentDocumentAsync(first.Id, Token));
        Assert.Empty(await _stockService.ListMovementsAsync(token: Token));
        Assert.Equal(0m, order.Lines[0].ShippedQuantity);

        var detail = Assert.IsType<SalesOrderDetail>(await _service.GetOrderAsync(order.Id, Token));
        Assert.Equal(40m, Assert.Single(detail.Lines).UnplannedQuantity);
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.PlanShipmentAsync(
            plan with { Shipment = input with { Lines = [new(lineId, _repo.ProductId, 41)] }, RequestId = Guid.NewGuid() },
            "sales", Token));
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CreateShipmentAsync(
            input with { Lines = [new(lineId, _repo.ProductId, 41)] }, "sales", Token));

        await _service.DispatchShipmentAsync(first.Id, "warehouse", Token);
        await _service.DispatchShipmentAsync(first.Id, "other-user", Token);
        Assert.Equal(ShipmentStatus.Shipped, first.Status);
        Assert.Equal("warehouse", first.DispatchedBy);
        Assert.Equal(SalesOrderStatus.PartiallyShipped, order.Status);
        Assert.Equal(60m, order.Lines[0].ShippedQuantity);
        var movement = Assert.Single(await _stockService.ListMovementsAsync(token: Token));
        Assert.Equal(60m, movement.Quantity);
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CancelShipmentAsync(first.Id, "sales", Token));
    }

    [Fact]
    public async Task CancellingAnOpenPlanFreesQuantityWithoutTouchingStock()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var input = new SaveShipment(order.Id, _repo.WarehouseId, null, null, [new(order.Lines[0].Id, _repo.ProductId, 100)]);
        var plan = new PlanShipment(input, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), Guid.NewGuid());
        var first = await _service.PlanShipmentAsync(plan, "sales", Token);

        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CancelOrderAsync(order.Id, Token));
        await _service.CancelShipmentAsync(first.Id, "sales", Token);
        await _service.CancelShipmentAsync(first.Id, "second", Token);
        Assert.Equal("sales", first.CancelledBy);
        Assert.Equal(ShipmentStatus.Cancelled, first.Status);
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.DispatchShipmentAsync(first.Id, "warehouse", Token));
        Assert.Null(await _service.GetShipmentDocumentAsync(first.Id, Token));
        Assert.Empty(await _stockService.ListMovementsAsync(token: Token));
        Assert.Equal(0m, order.Lines[0].ShippedQuantity);

        var replacement = await _service.PlanShipmentAsync(plan with { RequestId = Guid.NewGuid() }, "sales", Token);
        Assert.Equal(ShipmentStatus.Planned, replacement.Status);
    }

    [Fact]
    public async Task DispatchDocumentKeepsTheCustomerAndProductDetailsFromShipmentTime()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var customer = Assert.IsType<Company>(await _repo.GetCustomerAsync(_repo.CustomerId, Token));
        customer.Address = "Test adresi";
        customer.City = "Bursa";
        var plan = new PlanShipment(new(order.Id, _repo.WarehouseId, null, null, [new(order.Lines[0].Id, _repo.ProductId, 10)]),
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), Guid.NewGuid());
        var shipment = await _service.PlanShipmentAsync(plan, "sales", Token);
        await _service.DispatchShipmentAsync(shipment.Id, "warehouse", Token);

        customer.Title = "Değişen müşteri";
        customer.Address = "Yeni adres";
        var product = Assert.IsType<Product>(await _repo.GetProductAsync(_repo.ProductId, Token));
        product.Name = "Değişen ürün";
        var warehouse = Assert.IsType<Warehouse>(await _repo.GetWarehouseAsync(_repo.WarehouseId, Token));
        warehouse.Name = "Değişen depo";

        var document = Assert.IsType<ShipmentDocument>(await _service.GetShipmentDocumentAsync(shipment.Id, Token));
        Assert.Equal("Test Müşteri", document.RecipientName);
        Assert.Equal("Test adresi, Bursa", document.RecipientAddress);
        Assert.Equal("Ana Depo", document.Shipment.WarehouseName);
        var line = Assert.Single(document.Shipment.Lines);
        Assert.Equal("Test Mamul", line.ProductName);
        Assert.Equal(order.Lines[0].Id, line.SalesOrderLineId);
    }

    [Fact]
    public async Task OvershipmentCreatesNoStockMovement()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CreateShipmentAsync(
            new(order.Id, _repo.WarehouseId, null, null, [new(order.Lines[0].Id, _repo.ProductId, 101m)]),
            "user1", Token));
        Assert.Empty(await _stockService.ListMovementsAsync(token: Token));
        Assert.Empty(await _service.ListShipmentsAsync(order.Id, Token));
        Assert.Equal(0m, order.Lines[0].ShippedQuantity);
    }

    [Fact]
    public async Task PartialInvoiceDoesNotCloseOrderAndCannotBeApprovedTwice()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var shipment = await _service.CreateShipmentAsync(
            new(order.Id, _repo.WarehouseId, null, null, [new(order.Lines[0].Id, _repo.ProductId, 50m)]),
            "user1", Token);
        var now = DateTimeOffset.UtcNow;
        var invoice = await _service.CreateInvoiceAsync(new(_repo.CustomerId, null, shipment.Id, now,
            now.AddDays(30), "SF-PARTIAL", null, [new(_repo.ProductId, 50m, 5m, 0m, 0.20m)]), "user1", Token);
        await _service.ApproveInvoiceAsync(invoice.Id, Token);

        Assert.Equal(order.Id, invoice.SalesOrderId);
        Assert.Equal(SalesOrderStatus.PartiallyShipped, order.Status);
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.ApproveInvoiceAsync(invoice.Id, Token));
        Assert.Equal(300m, _repo.GetCariCreditTotal());
    }

    [Fact]
    public async Task PlanningCreatesOneWorkOrderAndShowsCorrectedGoodQuantity()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var plan = new PlanSalesProduction(order.Id, order.Lines[0].Id,
            _repo.Route.LineId, _repo.Route.ShiftId, new("supervisor", false, true));

        var created = await _service.PlanProductionAsync(plan, Token);
        var replay = await _service.PlanProductionAsync(plan, Token);
        Assert.Equal(created.WorkOrderId, replay.WorkOrderId);
        Assert.Equal(100, created.TargetQuantity);
        Assert.Equal(SalesOrderStatus.InProduction, order.Status);
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.PlanProductionAsync(plan with { ShiftId = Guid.NewGuid() }, Token));
        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CancelOrderAsync(order.Id, Token));

        var workOrder = Assert.Single(await _repo.ListProductionOrdersAsync(order.Id, Token));
        var lot = new PartLot { Code = "KASA-01", OpenedBy = "operator" };
        var report = new ProductionReport { GoodQuantity = 50, ScrapQuantity = 2, RecordedBy = "operator" };
        lot.Reports.Add(report);
        workOrder.PartLots.Add(lot);

        var detail = Assert.IsType<SalesOrderDetail>(await _service.GetOrderAsync(order.Id, Token));
        Assert.Equal(50, Assert.IsType<SalesProductionProgress>(Assert.Single(detail.Lines).Production).GoodQuantity);

        report.Revisions.Add(new ProductionRevision
        {
            Version = 1,
            Good = 47,
            Scrap = 5,
            Reason = "Sayım düzeltmesi",
            ChangedBy = "supervisor"
        });
        report.Revisions.Add(new ProductionRevision
        {
            Version = 2,
            AdditionalQualityScrap = 3,
            Reason = "Kalite ıskartası",
            ChangedBy = "quality"
        });
        detail = Assert.IsType<SalesOrderDetail>(await _service.GetOrderAsync(order.Id, Token));
        Assert.Equal(44, Assert.IsType<SalesProductionProgress>(Assert.Single(detail.Lines).Production).GoodQuantity);
    }

    [Fact]
    public async Task MaterialBlockPreservesDispatchedLotAndStopsPendingLot()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var line = Assert.Single(order.Lines);
        await _service.PlanProductionAsync(new(order.Id, line.Id,
            _repo.Route.LineId, _repo.Route.ShiftId, new("supervisor", false, true)), Token);
        var workOrder = Assert.Single(await _repo.ListProductionOrdersAsync(order.Id, Token));
        var material = new MaterialLot { Id = Guid.NewGuid(), Code = "SAC-RECALL" };
        var now = DateTimeOffset.UtcNow;
        var shippedLot = Output("KASA-01", 8);
        var pendingLot = Output("KASA-02", 10);
        workOrder.PartLots.AddRange([shippedLot, pendingLot]);
        workOrder.ClosedAt = now;
        workOrder.Inventory = new WorkOrderInventory
        {
            WorkOrderId = workOrder.Id,
            WarehouseId = _repo.WarehouseId,
            Warehouse = Assert.IsType<Warehouse>(await _repo.GetWarehouseAsync(_repo.WarehouseId, Token)),
            PostedAt = now,
            PostedGood = 18
        };

        var noLot = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateShipmentAsync(Input(null, 4), "sales", Token));
        Assert.Equal(ProductionError.Conflict, noLot.Error);
        var shipped = await _service.CreateShipmentAsync(Input(shippedLot.Id, 4), "sales", Token);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, ShiftSchedulingService.TimeZone).DateTime);
        var request = new PlanShipment(Input(pendingLot.Id, 6), date, Guid.NewGuid());
        var planned = await _service.PlanShipmentAsync(request, "sales", Token);
        Assert.Equal(planned.Id, (await _service.PlanShipmentAsync(request, "sales", Token)).Id);
        var overbooked = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.PlanShipmentAsync(new PlanShipment(Input(pendingLot.Id, 5), date, Guid.NewGuid()), "sales", Token));
        Assert.Equal(ProductionError.InvalidQuantity, overbooked.Error);

        material.BlockedAt = now.AddSeconds(1);
        var blocked = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.DispatchShipmentAsync(planned.Id, "warehouse", Token));
        Assert.Equal(ProductionError.BlockedPartLot, blocked.Error);
        Assert.Equal(ShipmentStatus.Planned, planned.Status);
        Assert.Equal(ShipmentStatus.Shipped, shipped.Status);
        Assert.Equal(shippedLot.Id, Assert.Single(shipped.Lines).PartLotId);
        Assert.Equal(4m, line.ShippedQuantity);
        Assert.Empty((await _service.GetShipmentLotChoicesAsync(order.Id, Token))[line.Id].Available);

        SaveShipment Input(Guid? lotId, decimal quantity) => new(order.Id, _repo.WarehouseId, null, null,
            [new(line.Id, _repo.ProductId, quantity) { PartLotId = lotId }]);

        PartLot Output(string code, int good)
        {
            var lot = new PartLot
            {
                Id = Guid.NewGuid(),
                Code = code,
                WorkOrderId = workOrder.Id,
                MaterialLotId = material.Id,
                MaterialLot = material,
                OpenedAt = now.AddHours(-1),
                ClosedAt = now,
                OpenedBy = "operator"
            };
            lot.Reports.Add(new ProductionReport { GoodQuantity = good, RecordedBy = "operator" });
            return lot;
        }
    }

    [Fact]
    public async Task PlanningRejectsUnapprovedOrderOrUnavailableRoute()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "sales", Token);
        var plan = new PlanSalesProduction(order.Id, order.Lines[0].Id,
            _repo.Route.LineId, _repo.Route.ShiftId, new("supervisor", false, true));

        await Assert.ThrowsAsync<ProductionRuleException>(() => _service.PlanProductionAsync(plan, Token));
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        var forbidden = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.PlanProductionAsync(plan with { Actor = new("operator", true, false) }, Token));
        Assert.Equal(ProductionError.Forbidden, forbidden.Error);
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.PlanProductionAsync(plan with { ShiftId = Guid.NewGuid() }, Token));

        Assert.Empty(await _repo.ListProductionOrdersAsync(order.Id, Token));
        Assert.Equal(SalesOrderStatus.Confirmed, order.Status);
    }

    [Fact]
    public async Task PlanningUsesUnshippedQuantityAndRejectsFractionalPieces()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(
            [new(_repo.ProductId, 100m, 5m, 0m, .2m), new(_repo.ProductId, 20.5m, 5m, 0m, .2m)]), "sales", Token);
        await _service.ConfirmOrderAsync(order.Id, "supervisor", Token);
        await _service.CreateShipmentAsync(new(order.Id, _repo.WarehouseId, null, null,
            [new(order.Lines[0].Id, _repo.ProductId, 40m)]), "sales", Token);
        var plan = new PlanSalesProduction(order.Id, order.Lines[0].Id,
            _repo.Route.LineId, _repo.Route.ShiftId, new("supervisor", false, true));

        var production = await _service.PlanProductionAsync(plan, Token);
        Assert.Equal(60, production.TargetQuantity);
        Assert.Equal(SalesOrderStatus.PartiallyShipped, order.Status);
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.PlanProductionAsync(plan with { OrderLineId = order.Lines[1].Id }, Token));
        Assert.Single(await _repo.ListProductionOrdersAsync(order.Id, Token));
    }

    // --- Fatura ---

    [Fact]
    public async Task ApprovedUblDraftUsesInvoiceTotalsAndPreservesText()
    {
        var customer = Assert.IsType<Company>(await _repo.GetCustomerAsync(_repo.CustomerId, Token));
        customer.Title = "Örnek & Çelik";
        customer.TaxNumber = "0000000001";
        customer.District = "Nilüfer";
        customer.City = "Bursa";
        var date = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.FromHours(3));
        var invoice = await _service.CreateInvoiceAsync(new(_repo.CustomerId, null, null, date, date.AddDays(30),
            "TST2026000000001", "Sayı < 20 & deneme", [
                new(_repo.ProductId, 4m, 15m, .10m, .20m),
                new(_repo.ProductId, 2m, 10m, 0m, .10m)
            ]), "sales", Token);
        await _service.ApproveInvoiceAsync(invoice.Id, Token);

        var xml = Assert.IsType<byte[]>(await _service.ExportUblInvoiceDraftAsync(invoice.Id, DemoIssuer(), Token));
        var repeated = Assert.IsType<byte[]>(await _service.ExportUblInvoiceDraftAsync(invoice.Id, DemoIssuer(), Token));
        Assert.Equal(xml, repeated);
        using var stream = new MemoryStream(xml);
        var invoiceXml = Assert.IsType<XElement>(XDocument.Load(stream).Root);
        XNamespace cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
        XNamespace cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
        XNamespace draft = "urn:uretimtakibi:ubl-tr:unsigned-draft:1";

        Assert.Equal("TR1.2", (string?)invoiceXml.Element(cbc + "CustomizationID"));
        Assert.Equal(invoice.Id.ToString("D"), (string?)invoiceXml.Element(cbc + "UUID"));
        Assert.Equal("2026-12-14", (string?)invoiceXml.Element(cbc + "IssueDate"));
        Assert.Equal("2027-01-13", (string?)invoiceXml.Element(cac + "PaymentTerms")?.Element(cbc + "PaymentDueDate"));
        Assert.Contains(invoiceXml.Elements(cbc + "Note"), note => note.Value == "Sayı < 20 & deneme");
        Assert.Contains(invoiceXml.Descendants(cbc + "Name"), name => name.Value == "Örnek & Çelik");
        Assert.Contains(invoiceXml.Descendants(cbc + "CitySubdivisionName"), district => district.Value == "Nilüfer");
        Assert.Single(invoiceXml.Descendants(draft + "UnsignedDraft"));
        Assert.Empty(invoiceXml.Descendants(XName.Get("Signature", "http://www.w3.org/2000/09/xmldsig#")));
        Assert.All(invoiceXml.Descendants(cbc + "InvoicedQuantity"), quantity => Assert.Equal("NIU", (string?)quantity.Attribute("unitCode")));

        var amounts = Assert.IsType<XElement>(invoiceXml.Element(cac + "LegalMonetaryTotal"));
        Assert.Equal(80m, (decimal?)amounts.Element(cbc + "LineExtensionAmount"));
        Assert.Equal(74m, (decimal?)amounts.Element(cbc + "TaxExclusiveAmount"));
        Assert.Equal(6m, (decimal?)amounts.Element(cbc + "AllowanceTotalAmount"));
        Assert.Equal(86.8m, (decimal?)amounts.Element(cbc + "PayableAmount"));
        var taxTotal = Assert.IsType<XElement>(invoiceXml.Element(cac + "TaxTotal"));
        Assert.Equal(12.8m, (decimal?)taxTotal.Element(cbc + "TaxAmount"));
        Assert.Equal(2, taxTotal.Elements(cac + "TaxSubtotal").Count());
        Assert.Equal(invoice.GrandTotal, _repo.GetCariCreditTotal());
    }

    [Fact]
    public async Task UblDraftRequiresInvoiceApprovalAndCompleteCompanyDetails()
    {
        var date = DateTimeOffset.UtcNow;
        var invoice = await _service.CreateInvoiceAsync(new(_repo.CustomerId, null, null, date, date.AddDays(7),
            "TST2026000000002", null, [new(_repo.ProductId, 4m, 10m, 0m, .20m)]), "sales", Token);

        var notApproved = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ExportUblInvoiceDraftAsync(invoice.Id, DemoIssuer(), Token));
        Assert.Equal(ProductionError.Conflict, notApproved.Error);

        await _service.ApproveInvoiceAsync(invoice.Id, Token);
        var missingBuyer = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ExportUblInvoiceDraftAsync(invoice.Id, DemoIssuer(), Token));
        Assert.Contains("Müşteri firma kartında", missingBuyer.Message);
        var missingIssuer = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ExportUblInvoiceDraftAsync(invoice.Id, new UblInvoiceParty(), Token));
        Assert.Contains("Satıcı ayarlarında", missingIssuer.Message);
    }

    private static UblInvoiceParty DemoIssuer() => new()
    {
        Title = "Üretim Takibi Demo",
        TaxNumber = "0000000000",
        District = "Osmangazi",
        City = "Bursa"
    };

    [Fact]
    public async Task CreateInvoiceWithDiscount()
    {
        var invoice = await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-001", null,
            [new(_repo.ProductId, 100, 50m, 0.10m, 0.20m)]), "user1", Token);
        var detail = await _service.GetInvoiceAsync(invoice.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(4500m, detail.TotalBeforeVat); // 100 * 50 * 0.90
        Assert.Equal(900m, detail.TotalVat); // 4500 * 0.20
        Assert.Equal(5400m, detail.GrandTotal);
    }

    [Fact]
    public async Task DuplicateInvoiceNoThrows()
    {
        await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-DUP", null, [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateInvoiceAsync(new SaveSalesInvoice(
                _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
                "SF-DUP", null, [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token));
    }

    [Fact]
    public async Task ApproveInvoiceCreatesCariCredit()
    {
        var invoice = await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-002", null, [new(_repo.ProductId, 100, 50m, 0m, 0.20m)]), "user1", Token);
        await _service.ApproveInvoiceAsync(invoice.Id, Token);
        var detail = await _service.GetInvoiceAsync(invoice.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(InvoiceStatus.Approved, detail.Status);
        Assert.Equal(6000m, _repo.GetCariCreditTotal()); // 100*50=5000 + 1000 vat = 6000
    }
}

// --- InMemory Repository ---
internal sealed class InMemorySalesRepository : ISalesRepository
{
    private readonly List<SalesOrder> _orders = [];
    private readonly List<WorkOrder> _workOrders = [];
    private readonly List<Shipment> _shipments = [];
    private readonly List<SalesInvoice> _invoices = [];
    private readonly List<CariTransaction> _cariTransactions = [];
    private readonly Dictionary<Guid, Company> _companies = [];
    private readonly Dictionary<Guid, Product> _products = [];
    private readonly Dictionary<Guid, Warehouse> _warehouses = [];
    private CariAccount? _cariAccount;
    private int _orderSeq;
    private int _shipmentSeq;

    public Guid CustomerId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid SupplierOnlyId { get; private set; }
    public SalesProductionRoute Route { get; } = new(Guid.NewGuid(), "PRES-01", Guid.NewGuid(), "V-01");

    public void SeedCustomer()
    {
        CustomerId = Guid.CreateVersion7();
        var company = new Company { Id = CustomerId, Code = "MUS-001", Title = "Test Müşteri", Type = CompanyType.Customer, CreatedAt = DateTimeOffset.UtcNow };
        company.Account = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = CustomerId, Company = company };
        _companies[CustomerId] = company;
        _cariAccount = company.Account;
    }

    public void SeedSupplierOnly()
    {
        SupplierOnlyId = Guid.CreateVersion7();
        _companies[SupplierOnlyId] = new Company { Id = SupplierOnlyId, Code = "TDR-001", Title = "Sadece Tedarikçi", Type = CompanyType.Supplier, CreatedAt = DateTimeOffset.UtcNow };
    }

    public void SeedProduct()
    {
        ProductId = Guid.CreateVersion7();
        _products[ProductId] = new Product { Id = ProductId, Code = "MM-001", Name = "Test Mamul", IdealCycleSeconds = 2m };
    }

    public void SeedWarehouse()
    {
        WarehouseId = Guid.CreateVersion7();
        _warehouses[WarehouseId] = new Warehouse { Id = WarehouseId, Code = "DP-001", Name = "Ana Depo", CreatedAt = DateTimeOffset.UtcNow };
    }

    public decimal GetCariCreditTotal() => _cariAccount?.CreditTotal ?? 0;

    public void SeedStockRepo(InMemoryStockRepository stockRepo)
    {
        stockRepo.SeedWarehouse(WarehouseId);
        stockRepo.SeedProductWithId(ProductId);
        // Seed initial stock so shipment exit works
    }

    public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(SalesOrderStatus? status, Guid? customerId, CancellationToken token)
    {
        IEnumerable<SalesOrder> q = _orders;
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (customerId.HasValue) q = q.Where(o => o.CustomerId == customerId.Value);
        return Task.FromResult<IReadOnlyList<SalesOrder>>(q.OrderByDescending(o => o.OrderDate).ToList());
    }

    public Task<SalesOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_orders.FirstOrDefault(o => o.Id == id));

    public Task<bool> LockOrderAsync(Guid orderId, CancellationToken token) =>
        Task.FromResult(_orders.Any(order => order.Id == orderId));

    public Task<IReadOnlyList<WorkOrder>> ListProductionOrdersAsync(Guid orderId, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<WorkOrder>>(_workOrders.Where(workOrder => _orders
            .Any(order => order.Id == orderId && order.Lines.Any(line => line.Id == workOrder.SalesOrderLineId))).ToArray());

    public Task<WorkOrder?> FindProductionOrderAsync(Guid orderLineId, CancellationToken token) =>
        Task.FromResult(_workOrders.SingleOrDefault(order => order.SalesOrderLineId == orderLineId));

    public Task<IReadOnlyList<SalesProductionRoute>> ListProductionRoutesAsync(string actorId, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<SalesProductionRoute>>(actorId == "supervisor" ? [Route] : []);

    public Task<SalesProductionRoute?> FindProductionRouteAsync(Guid lineId, Guid shiftId, string actorId, CancellationToken token) =>
        Task.FromResult<SalesProductionRoute?>(actorId == "supervisor" && lineId == Route.LineId && shiftId == Route.ShiftId ? Route : null);

    public void AddProductionOrder(WorkOrder order) => _workOrders.Add(order);

    public Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        Task.FromResult(_orders.Any(o => o.OrderNo == orderNo));

    public Task AddOrderAsync(SalesOrder order, CancellationToken token)
    {
        if (_companies.TryGetValue(order.CustomerId, out var customer))
            typeof(SalesOrder).GetProperty("Customer")!.SetValue(order, customer);
        foreach (var line in order.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(SalesOrderLine).GetProperty("Product")!.SetValue(line, product);
        _orders.Add(order);
        return Task.CompletedTask;
    }

    public Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_orderSeq);

    public Task<IReadOnlyList<Shipment>> ListShipmentsAsync(Guid? orderId, CancellationToken token)
    {
        IEnumerable<Shipment> q = _shipments;
        if (orderId.HasValue) q = q.Where(s => s.SalesOrderId == orderId.Value);
        return Task.FromResult<IReadOnlyList<Shipment>>(q.OrderByDescending(s => s.ShipmentDate).ToList());
    }

    public Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_shipments.FirstOrDefault(s => s.Id == id));

    public Task<Guid?> FindShipmentOrderIdAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_shipments.FirstOrDefault(shipment => shipment.Id == id)?.SalesOrderId);

    public Task<Shipment?> FindShipmentPlanAsync(Guid requestId, CancellationToken token) =>
        Task.FromResult(_shipments.FirstOrDefault(shipment => shipment.PlanRequestId == requestId));

    public Task AddShipmentAsync(Shipment shipment, CancellationToken token)
    {
        typeof(Shipment).GetProperty("SalesOrder")!.SetValue(shipment, _orders.FirstOrDefault(o => o.Id == shipment.SalesOrderId));
        if (_warehouses.TryGetValue(shipment.WarehouseId, out var wh))
            typeof(Shipment).GetProperty("Warehouse")!.SetValue(shipment, wh);
        foreach (var line in shipment.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(ShipmentLine).GetProperty("Product")!.SetValue(line, product);
        _shipments.Add(shipment);
        return Task.CompletedTask;
    }

    public Task<int> GetNextShipmentSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_shipmentSeq);

    public Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        IEnumerable<SalesInvoice> q = _invoices;
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        return Task.FromResult<IReadOnlyList<SalesInvoice>>(q.OrderByDescending(i => i.InvoiceDate).ToList());
    }

    public Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_invoices.FirstOrDefault(i => i.Id == id));

    public Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        Task.FromResult(_invoices.Any(i => i.InvoiceNo == invoiceNo));

    public Task<bool> HasInvoiceForShipmentAsync(Guid shipmentId, CancellationToken token) =>
        Task.FromResult(_invoices.Any(invoice => invoice.ShipmentId == shipmentId && invoice.Status != InvoiceStatus.Cancelled));

    public Task<IReadOnlyList<(Guid ProductId, decimal Quantity)>> ListOrderInvoiceQuantitiesAsync(
        Guid orderId, CancellationToken token, bool approvedOnly = false) =>
        Task.FromResult<IReadOnlyList<(Guid ProductId, decimal Quantity)>>(_invoices
            .Where(invoice => invoice.SalesOrderId == orderId && invoice.Status != InvoiceStatus.Cancelled
                && (!approvedOnly || invoice.Status == InvoiceStatus.Approved))
            .SelectMany(invoice => invoice.Lines).Select(line => (line.ProductId, line.Quantity)).ToList());

    public Task AddInvoiceAsync(SalesInvoice invoice, CancellationToken token)
    {
        if (_companies.TryGetValue(invoice.CustomerId, out var customer))
            typeof(SalesInvoice).GetProperty("Customer")!.SetValue(invoice, customer);
        foreach (var line in invoice.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(SalesInvoiceLine).GetProperty("Product")!.SetValue(line, product);
        _invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task<Company?> GetCustomerAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_companies.GetValueOrDefault(id));

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_products.GetValueOrDefault(id));

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_warehouses.GetValueOrDefault(id));

    public Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        Task.FromResult(_companies.TryGetValue(companyId, out var c) ? c.Account : null);

    public Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token)
    {
        _cariTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken token) =>
        operation(token);

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
