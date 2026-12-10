using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ErpOrderIntakeTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly ErpWorkOrder Request = new("sat-1001", "pres-01", "p-01", "vardiya-01", 500);
    private readonly IntakeStore store = new();

    [Fact]
    public async Task Repeat_with_same_data_returns_existing_order_and_keeps_its_cycle()
    {
        var service = new ErpOrderIntakeService(store);
        var first = await service.ReceiveAsync(Request, Token);
        store.Cycle = 9m;
        store.IsClosed = true;
        var replay = await service.ReceiveAsync(Request with { ExternalOrderNumber = " SAT-1001 " }, Token);

        Assert.Equal(ErpIntakeStatus.Created, first.Status);
        Assert.Equal(ErpIntakeStatus.Replayed, replay.Status);
        Assert.Equal(first.Order, replay.Order);
        var order = Assert.Single(store.Orders);
        Assert.Equal("ERP-SAT-1001", order.Number);
        Assert.Equal("SAT-1001", order.ExternalOrderNumber);
        Assert.Equal(2.4m, order.IdealCycleSeconds);
    }

    [Theory]
    [InlineData("PRES-99", "P-01", "VARDIYA-01", 500)]
    [InlineData("PRES-01", "P-02", "VARDIYA-01", 500)]
    [InlineData("PRES-01", "P-01", "VARDIYA-02", 500)]
    [InlineData("PRES-01", "P-01", "VARDIYA-01", 501)]
    public async Task Same_external_number_with_changed_content_conflicts(string line, string product, string shift, int quantity)
    {
        var service = new ErpOrderIntakeService(store);
        await service.ReceiveAsync(Request, Token);

        var result = await service.ReceiveAsync(new(Request.ExternalOrderNumber, line, product, shift, quantity), Token);
        Assert.Equal(ErpIntakeStatus.Conflict, result.Status);
        Assert.Equal(500, Assert.Single(store.Orders).TargetQuantity);
    }

    [Fact]
    public async Task Unknown_or_closed_routing_and_invalid_payload_do_not_create_an_order()
    {
        var service = new ErpOrderIntakeService(store);
        Assert.Equal(ErpIntakeStatus.Invalid, (await service.ReceiveAsync(Request with { TargetQuantity = 0 }, Token)).Status);
        Assert.Equal(ErpIntakeStatus.Invalid, (await service.ReceiveAsync(Request with { ExternalOrderNumber = "../10" }, Token)).Status);
        Assert.Equal(ErpIntakeStatus.UnavailableRouting, (await service.ReceiveAsync(Request with { ProductCode = "P-99" }, Token)).Status);
        store.IsClosed = true;
        Assert.Equal(ErpIntakeStatus.UnavailableRouting, (await service.ReceiveAsync(Request, Token)).Status);
        Assert.Empty(store.Orders);
    }

    private sealed class IntakeStore : IErpOrderRepository
    {
        private readonly ProductionLine line = new() { Id = Guid.NewGuid(), Code = "PRES-01", Name = "Pres" };
        private readonly Guid productId = Guid.NewGuid();
        private readonly Guid shiftId = Guid.NewGuid();
        public List<WorkOrder> Orders { get; } = [];
        public decimal Cycle { get; set; } = 2.4m;
        public bool IsClosed { get; set; }

        public Task<ErpIntakeResult> ReceiveAsync(string number, string lineCode,
            Func<WorkOrder?, Guid?, CancellationToken, Task<ErpIntakeResult>> receive, CancellationToken token)
            => receive(Orders.SingleOrDefault(order => order.Number == number), lineCode == line.Code ? line.Id : null, token);

        public Task<ErpRouting?> FindRoutingAsync(Guid lineId, string productCode, string shiftCode, CancellationToken token)
            => Task.FromResult<ErpRouting?>(lineId == line.Id && productCode == "P-01" && shiftCode == "VARDIYA-01"
                ? new(line, new Product { Id = productId, Code = productCode, Name = "Sac", IdealCycleSeconds = Cycle },
                    new Shift { Id = shiftId, Code = shiftCode, LineId = line.Id, ClosedAt = IsClosed ? DateTimeOffset.UtcNow : null })
                : null);

        public void Add(WorkOrder order) => Orders.Add(order);
    }
}
