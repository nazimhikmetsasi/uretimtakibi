using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;
using UretimTakibi.Infrastructure;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class SqlConcurrencyTests(SqlConcurrencyDatabase database) : IClassFixture<SqlConcurrencyDatabase>
{
    public static bool SqlServerEnabled => SqlConcurrencyDatabase.Enabled;
    private const string SkipReason = "Set URETIMTAKIBI_SQL_TEST_CONNECTION to run SQL Server concurrency tests.";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly TimeProvider Clock = new FixedClock();

    [Fact(SkipUnless = nameof(SqlServerEnabled), Skip = SkipReason)]
    public async Task ReplayedProductionReportAddsOneReportAndOneErpMessage()
    {
        var (order, lot) = await OpenLotAsync();
        var request = new RecordProduction(order.Id, lot.Id, Guid.NewGuid(), 37, 2, "operator-1");
        var (first, replay) = await database.OverlapAsync(
            (context, ct) => Production(context).RecordAsync(request, ct),
            (context, ct) => Production(context).RecordAsync(request, ct),
            ProductionOrderRead);

        Assert.Equal(first.Id, replay.Id);
        await AssertProductionAsync(order.Id, lot.Id, expectedReports: 1, expectedGood: 37, expectedScrap: 2);
    }

    [Fact(SkipUnless = nameof(SqlServerEnabled), Skip = SkipReason)]
    public async Task DifferentOperatorsOnSameOrderKeepBothReportsAndErpMessages()
    {
        var (order, lot) = await OpenLotAsync();
        var first = new RecordProduction(order.Id, lot.Id, Guid.NewGuid(), 37, 2, "operator-1");
        var second = new RecordProduction(order.Id, lot.Id, Guid.NewGuid(), 23, 1, "operator-2");
        var results = await database.OverlapAsync(
            (context, ct) => Production(context).RecordAsync(first, ct),
            (context, ct) => Production(context).RecordAsync(second, ct),
            ProductionOrderRead);

        Assert.NotEqual(results.First.Id, results.Second.Id);
        Assert.Equal(first.Actor, results.First.RecordedBy);
        Assert.Equal(second.Actor, results.Second.RecordedBy);
        await AssertProductionAsync(order.Id, lot.Id, expectedReports: 2, expectedGood: 60, expectedScrap: 3);
    }

    [Theory(SkipUnless = nameof(SqlServerEnabled), Skip = SkipReason)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QualityBlockAndShipmentFollowCommitOrder(bool qualityFirst)
    {
        var shipment = await PlanShipmentAsync();

        Task<ProductionError?> Block(ProductionDbContext context, CancellationToken token) =>
            RuleOutcomeAsync(() => new QualityService(new SqlQualityRepository(context), Clock)
                .BlockMaterialAsync(shipment.MaterialId, "Yüzey kusuru", "quality", token));

        Task<ProductionError?> Dispatch(ProductionDbContext context, CancellationToken token) =>
            RuleOutcomeAsync(() => Sales(context).DispatchShipmentAsync(shipment.ShipmentId, "warehouse", token));

        var (first, second) = qualityFirst
            ? await database.OverlapAsync(Block, Dispatch, sql => sql.Contains("[MaterialLots]", StringComparison.Ordinal))
            : await database.OverlapAsync(Dispatch, Block, sql => sql.Contains("[dbo].[MaterialLots] WITH (UPDLOCK, HOLDLOCK)", StringComparison.Ordinal));

        Assert.Null(first);
        Assert.Equal(qualityFirst ? ProductionError.BlockedPartLot : null, second);
        await AssertShipmentAsync(shipment, dispatched: !qualityFirst);

        await using var read = database.CreateContext();
        var material = await read.MaterialLots.AsNoTracking().SingleAsync(lot => lot.Id == shipment.MaterialId, Token);
        Assert.NotNull(material.BlockedAt);
        Assert.Equal("Yüzey kusuru", material.BlockReason);
        Assert.Null((await read.Set<PartLotReview>().AsNoTracking()
            .SingleAsync(review => review.PartLotId == shipment.LotId, Token)).Decision);
        var impact = await new QualityImpactService(new SqlQualityImpactRepository(read)).GetAsync(shipment.MaterialId, Token);
        var trace = Assert.Single(Assert.IsType<QualityImpactReport>(impact).Shipments);
        Assert.Equal(shipment.LotId, trace.PartLotId);
        Assert.Equal(qualityFirst ? ShipmentStatus.Planned : ShipmentStatus.Shipped, trace.Status);
    }

    [Fact(SkipUnless = nameof(SqlServerEnabled), Skip = SkipReason)]
    public async Task ConcurrentShipmentApprovalsCreateOneStockExit()
    {
        var shipment = await PlanShipmentAsync();
        var (first, replay) = await database.OverlapAsync(
            (context, ct) => RuleOutcomeAsync(() => Sales(context).DispatchShipmentAsync(shipment.ShipmentId, "warehouse-1", ct)),
            (context, ct) => RuleOutcomeAsync(() => Sales(context).DispatchShipmentAsync(shipment.ShipmentId, "warehouse-2", ct)),
            sql => sql.Contains("[erp].[Shipments]", StringComparison.Ordinal));

        Assert.Null(first);
        Assert.Null(replay);
        await AssertShipmentAsync(shipment, dispatched: true);

        await using var read = database.CreateContext();
        var result = await read.Set<Shipment>().AsNoTracking().SingleAsync(item => item.Id == shipment.ShipmentId, Token);
        Assert.Equal("warehouse-1", result.DispatchedBy);
    }

    private async Task<(WorkOrder Order, LotDetails Lot)> OpenLotAsync()
    {
        await using var context = database.CreateContext();
        var seed = SeedProduction(context);
        var order = NewOrder(seed, null, Clock.GetUtcNow());
        context.WorkOrders.Add(order);
        await context.SaveChangesAsync(Token);

        var lot = await Production(context).SelectMaterialAsync(new(order.Id, seed.Material.Id, null, Guid.NewGuid(), "operator-1"), Token);
        return (order, lot);
    }

    private async Task AssertProductionAsync(Guid orderId, Guid lotId, int expectedReports, int expectedGood, int expectedScrap)
    {
        await using var read = database.CreateContext();
        var reports = await read.Set<ProductionReport>().AsNoTracking()
            .Where(report => report.PartLotId == lotId).Include(report => report.ErpMessages).ToListAsync(Token);
        Assert.Equal(expectedReports, reports.Count);
        Assert.Equal(expectedGood, reports.Sum(report => report.GoodQuantity));
        Assert.Equal(expectedScrap, reports.Sum(report => report.ScrapQuantity));
        Assert.All(reports, report =>
        {
            var message = Assert.Single(report.ErpMessages);
            Assert.Equal(report.Id, message.ReportId);
            Assert.Equal(report.GoodQuantity, message.GoodQuantity);
            Assert.Equal(report.ScrapQuantity, message.ScrapQuantity);
        });
        var order = await read.WorkOrders.AsNoTracking().SingleAsync(order => order.Id == orderId, Token);
        Assert.Equal(1 + expectedReports, order.ActivityVersion);
    }

    private async Task<ShipmentCase> PlanShipmentAsync()
    {
        await using var context = database.CreateContext();
        var seed = SeedProduction(context);
        var now = Clock.GetUtcNow();
        var customer = new Company { Id = Guid.NewGuid(), Code = $"C-{seed.Code}", Title = "Test müşterisi", Type = CompanyType.Customer };
        var warehouse = new Warehouse { Id = Guid.NewGuid(), Code = $"D-{seed.Code}", Name = "Mamul deposu" };
        var orderId = Guid.NewGuid();
        var salesLine = new SalesOrderLine
        {
            Id = Guid.NewGuid(),
            SalesOrderId = orderId,
            ProductId = seed.Product.Id,
            Quantity = 40,
            UnitPrice = 10,
            Product = seed.Product
        };
        var salesOrder = new SalesOrder
        {
            Id = orderId,
            OrderNo = $"SO-{seed.Code}",
            CustomerId = customer.Id,
            Customer = customer,
            OrderDate = now,
            Status = SalesOrderStatus.InProduction,
            CreatedAt = now,
            CreatedBy = "sales",
            Lines = [salesLine]
        };
        var workOrder = NewOrder(seed, salesLine.Id, now);
        var partLot = new PartLot
        {
            Id = Guid.NewGuid(),
            Code = $"PL-{seed.Code}",
            WorkOrderId = workOrder.Id,
            MaterialLotId = seed.Material.Id,
            MaterialLot = seed.Material,
            Sequence = 1,
            OpenedAt = now.AddMinutes(-30),
            OpenedBy = "operator",
            OpenRequestId = Guid.NewGuid(),
            ClosedAt = now
        };
        partLot.Reports.Add(new ProductionReport
        {
            Id = Guid.NewGuid(),
            WorkOrderId = workOrder.Id,
            PartLotId = partLot.Id,
            ShiftId = seed.Shift.Id,
            RequestId = Guid.NewGuid(),
            ProducedAt = now.AddMinutes(-10),
            RecordedAt = now.AddMinutes(-10),
            GoodQuantity = 40,
            RecordedBy = "operator"
        });
        workOrder.PartLots.Add(partLot);
        workOrder.Inventory = new WorkOrderInventory
        {
            WorkOrderId = workOrder.Id,
            WarehouseId = warehouse.Id,
            Warehouse = warehouse,
            ReservedAt = now.AddMinutes(-30),
            PostedAt = now,
            PostedGood = 40,
            PostedProcessed = 40
        };
        context.AddRange(customer, warehouse, salesOrder, workOrder, new StockBalance
        {
            Id = Guid.NewGuid(),
            WarehouseId = warehouse.Id,
            ProductId = seed.Product.Id,
            Quantity = 40,
            UnitCost = 5
        });
        await context.SaveChangesAsync(Token);

        var shipment = await Sales(context).PlanShipmentAsync(new(
            new(salesOrder.Id, warehouse.Id, null, null, [new(salesLine.Id, seed.Product.Id, 12) { PartLotId = partLot.Id }]),
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, ShiftSchedulingService.TimeZone).DateTime),
            Guid.NewGuid()), "sales", Token);
        return new ShipmentCase(shipment.Id, partLot.Id, seed.Material.Id, salesLine.Id, warehouse.Id, seed.Product.Id);
    }

    private async Task AssertShipmentAsync(ShipmentCase sample, bool dispatched)
    {
        await using var read = database.CreateContext();
        var shipment = await read.Set<Shipment>().AsNoTracking()
            .Include(item => item.Lines).SingleAsync(item => item.Id == sample.ShipmentId, Token);
        Assert.Equal(dispatched ? ShipmentStatus.Shipped : ShipmentStatus.Planned, shipment.Status);
        Assert.Equal(sample.LotId, Assert.Single(shipment.Lines).PartLotId);
        var stock = await read.Set<StockBalance>().AsNoTracking()
            .SingleAsync(item => item.WarehouseId == sample.WarehouseId && item.ProductId == sample.ProductId, Token);
        Assert.Equal(dispatched ? 28m : 40m, stock.Quantity);
        var salesLine = await read.Set<SalesOrderLine>().AsNoTracking().SingleAsync(item => item.Id == sample.SalesLineId, Token);
        Assert.Equal(dispatched ? 12m : 0m, salesLine.ShippedQuantity);

        var movements = await read.Set<StockMovement>().AsNoTracking()
            .Where(item => item.ReferenceId == sample.ShipmentId).ToListAsync(Token);
        if (dispatched)
        {
            var movement = Assert.Single(movements);
            Assert.Equal(StockMovementType.SaleOut, movement.Type);
            Assert.Equal(12m, movement.Quantity);
        }
        else
            Assert.Empty(movements);
    }

    private static ProductionService Production(ProductionDbContext context) => new(new SqlProductionRepository(context), Clock);

    private static SalesService Sales(ProductionDbContext context) =>
        new(new SqlSalesRepository(context), new StockService(new SqlStockRepository(context), Clock), Clock);

    private static async Task<ProductionError?> RuleOutcomeAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return null;
        }
        catch (ProductionRuleException error)
        {
            return error.Error;
        }
    }

    private static bool ProductionOrderRead(string sql) =>
        sql.Contains("[WorkOrders]", StringComparison.Ordinal);

    private static ProductionSeed SeedProduction(ProductionDbContext context)
    {
        var code = Guid.NewGuid().ToString("N")[..8];
        var line = new ProductionLine { Id = Guid.NewGuid(), Code = $"L-{code}", Name = "Test pres hattı" };
        var product = new Product { Id = Guid.NewGuid(), Code = $"P-{code}", Name = "Test parçası", IdealCycleSeconds = 1 };
        var shift = new Shift { Id = Guid.NewGuid(), LineId = line.Id, Code = $"V-{code}" };
        var material = new MaterialLot { Id = Guid.NewGuid(), Code = $"SAC-{code}" };
        context.AddRange(line, product, shift, material);
        return new ProductionSeed(code, line, product, shift, material);
    }

    private static WorkOrder NewOrder(ProductionSeed seed, Guid? salesLineId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        Number = $"UE-{seed.Code}",
        ExternalOrderNumber = salesLineId is null ? $"ERP-{seed.Code}" : null,
        ProductId = seed.Product.Id,
        Product = seed.Product,
        LineId = seed.Line.Id,
        Line = seed.Line,
        ShiftId = seed.Shift.Id,
        Shift = seed.Shift,
        TargetQuantity = 100,
        IdealCycleSeconds = seed.Product.IdealCycleSeconds,
        RequiresInventoryControl = salesLineId.HasValue,
        SalesOrderLineId = salesLineId,
        StartedAt = salesLineId.HasValue ? now.AddMinutes(-30) : null,
        ClosedAt = salesLineId.HasValue ? now : null
    };

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    }

    private sealed record ProductionSeed(string Code, ProductionLine Line, Product Product, Shift Shift, MaterialLot Material);
    private sealed record ShipmentCase(Guid ShipmentId, Guid LotId, Guid MaterialId, Guid SalesLineId, Guid WarehouseId, Guid ProductId);
}
