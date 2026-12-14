using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;
using UretimTakibi.Application;

namespace UretimTakibi.Infrastructure;

public static class DemoData
{
    public static async Task InitializeAsync(
        ProductionDbContext database, RoleManager<IdentityRole> roles,
        UserManager<IdentityUser> users, string password, CancellationToken cancellationToken)
    {
        foreach (var (name, role) in new[]
        {
            ("operator", ProductionRoles.Operator),
            ("kalite", ProductionRoles.Quality),
            ("vardiya", ProductionRoles.Supervisor),
            ("satis", ProductionRoles.Satis),
            ("satinalma", ProductionRoles.SatinAlma),
            ("muhasebe", ProductionRoles.Muhasebe),
            ("planlama", ProductionRoles.UretimPlanlama),
            ("yonetici", ProductionRoles.Yonetici)
        })
        {
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)));

            var user = await users.FindByNameAsync(name);
            if (user is null)
            {
                user = new IdentityUser(name);
                Check(await users.CreateAsync(user, password));
            }
            if (!await users.IsInRoleAsync(user, role))
                Check(await users.AddToRoleAsync(user, role));
        }

        var supervisor = await users.FindByNameAsync("vardiya")
            ?? throw new InvalidOperationException("Demo vardiya sorumlusu oluşturulamadı.");
        var existingOrder = await database.WorkOrders.Where(order => order.Number == "UE-024")
            .Select(order => new { order.ShiftId, order.Product }).SingleOrDefaultAsync(cancellationToken);
        if (existingOrder is not null)
        {
            var shiftId = existingOrder.ShiftId;
            if (!await database.Set<ShiftSupervisor>().AnyAsync(
                    assignment => assignment.ShiftId == shiftId && assignment.UserId == supervisor.Id, cancellationToken))
            {
                database.Add(new ShiftSupervisor { ShiftId = shiftId, UserId = supervisor.Id });
                await database.SaveChangesAsync(cancellationToken);
            }
            await SeedErpDataAsync(database, existingOrder.Product, cancellationToken);
            return;
        }

        var line = new ProductionLine { Id = Guid.NewGuid(), Code = "PRES-01", Name = "Örnek pres hattı" };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = "P-01",
            Name = "Sac destek parçası",
            IdealCycleSeconds = 2m
        };
        var shift = new Shift { Id = Guid.NewGuid(), Code = "VARDIYA-01", LineId = line.Id };
        database.AddRange(line, product, shift, new ShiftSupervisor { ShiftId = shift.Id, UserId = supervisor.Id },
            new Product { Id = Guid.NewGuid(), Code = "P-02", Name = "Sac bağlantı parçası", IdealCycleSeconds = 2.4m },
            new MaterialLot { Id = Guid.NewGuid(), Code = "SAC-012" },
            new MaterialLot { Id = Guid.NewGuid(), Code = "SAC-013" },
            new WorkOrder
            {
                Id = Guid.NewGuid(),
                Number = "UE-024",
                LineId = line.Id,
                ProductId = product.Id,
                ShiftId = shift.Id,
                TargetQuantity = 500,
                IdealCycleSeconds = product.IdealCycleSeconds
            });
        await database.SaveChangesAsync(cancellationToken);

        await SeedErpDataAsync(database, product, cancellationToken);
    }

    private static async Task SeedErpDataAsync(ProductionDbContext db, Product existingProduct, CancellationToken token)
    {
        if (await db.Set<Company>().AnyAsync(token)) return;

        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.Date);

        // --- Firmalar + Cari ---
        var customer1 = new Company { Id = Guid.CreateVersion7(), Code = "MUS-001", Title = "Yıldız Otomotiv A.Ş.", Type = CompanyType.Customer, TaxOffice = "Bursa", TaxNumber = "1234567890", City = "Bursa", Phone = "0224 111 22 33", CreatedAt = now };
        var customer2 = new Company { Id = Guid.CreateVersion7(), Code = "MUS-002", Title = "Anadolu Metal San.", Type = CompanyType.Customer, TaxOffice = "İstanbul", TaxNumber = "9876543210", City = "İstanbul", CreatedAt = now };
        var supplier1 = new Company { Id = Guid.CreateVersion7(), Code = "TEK-001", Title = "Demir Çelik Ltd.", Type = CompanyType.Supplier, TaxOffice = "İzmit", TaxNumber = "5556667788", City = "Kocaeli", CreatedAt = now };
        var supplier2 = new Company { Id = Guid.CreateVersion7(), Code = "TEK-002", Title = "Polimer Kimya A.Ş.", Type = CompanyType.Both, TaxOffice = "Ankara", TaxNumber = "1112223344", City = "Ankara", CreatedAt = now };
        db.AddRange(customer1, customer2, supplier1, supplier2);

        var cari1 = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = customer1.Id, DebitTotal = 125_000m, CreditTotal = 80_000m };
        var cari2 = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = customer2.Id, DebitTotal = 60_000m, CreditTotal = 60_000m };
        var cari3 = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = supplier1.Id, DebitTotal = 45_000m, CreditTotal = 90_000m };
        var cari4 = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = supplier2.Id, DebitTotal = 10_000m, CreditTotal = 15_000m };
        db.AddRange(cari1, cari2, cari3, cari4);

        // Cari transactions — overdue receivable from customer1
        db.AddRange(
            new CariTransaction { Id = Guid.CreateVersion7(), AccountId = cari1.Id, Type = CariTransactionType.InvoiceDebit, Description = "Fatura #F-2024-001", Debit = 45_000m, TransactionDate = now.AddDays(-45), DueDate = now.AddDays(-15), CreatedAt = now },
            new CariTransaction { Id = Guid.CreateVersion7(), AccountId = cari1.Id, Type = CariTransactionType.Collection, Description = "Tahsilat", Credit = 30_000m, TransactionDate = now.AddDays(-10), CreatedAt = now },
            new CariTransaction { Id = Guid.CreateVersion7(), AccountId = cari2.Id, Type = CariTransactionType.InvoiceDebit, Description = "Fatura #F-2024-002", Debit = 60_000m, TransactionDate = now.AddDays(-30), DueDate = now.AddDays(15), CreatedAt = now },
            new CariTransaction { Id = Guid.CreateVersion7(), AccountId = cari3.Id, Type = CariTransactionType.InvoiceCredit, Description = "Alım faturası #A-001", Credit = 90_000m, TransactionDate = now.AddDays(-20), DueDate = now.AddDays(-5), CreatedAt = now }
        );

        // --- Ürünler (hammadde + yarı mamul) ---
        var rawSteel = new Product { Id = Guid.CreateVersion7(), Code = "HAM-001", Name = "Sac rulo (1.5mm)", IdealCycleSeconds = 0, Type = ProductType.RawMaterial, Unit = ProductUnit.Kg, UnitCost = 32m, MinStockLevel = 500m };
        var rawPlastic = new Product { Id = Guid.CreateVersion7(), Code = "HAM-002", Name = "ABS granül", IdealCycleSeconds = 0, Type = ProductType.RawMaterial, Unit = ProductUnit.Kg, UnitCost = 18m, MinStockLevel = 200m };
        var rawBolt = new Product { Id = Guid.CreateVersion7(), Code = "HAM-003", Name = "M8 cıvata seti", IdealCycleSeconds = 0, Type = ProductType.RawMaterial, Unit = ProductUnit.Piece, UnitCost = 1.5m, MinStockLevel = 1000m };
        var semiPart = new Product { Id = Guid.CreateVersion7(), Code = "YM-001", Name = "Preslenmiş sac braket", IdealCycleSeconds = 1.8m, Type = ProductType.SemiFinished, Unit = ProductUnit.Piece, UnitCost = 45m, MinStockLevel = 100m };
        var finishedAssembly = new Product { Id = Guid.CreateVersion7(), Code = "MML-001", Name = "Motor montaj braketi", IdealCycleSeconds = 3.5m, Type = ProductType.Finished, Unit = ProductUnit.Piece, UnitCost = 120m, MinStockLevel = 50m };
        // existingProduct already has P-01
        db.AddRange(rawSteel, rawPlastic, rawBolt, semiPart, finishedAssembly);

        // --- BOM ---
        var bom1 = new BomHeader
        {
            Id = Guid.CreateVersion7(),
            ProductId = finishedAssembly.Id,
            Version = 1,
            ValidFrom = now.AddMonths(-6),
            CreatedAt = now,
            CreatedBy = "demo",
            Lines = {
            new BomLine { Id = Guid.CreateVersion7(), ComponentId = semiPart.Id, Quantity = 2, SortOrder = 1 },
            new BomLine { Id = Guid.CreateVersion7(), ComponentId = rawBolt.Id, Quantity = 8, SortOrder = 2 },
            new BomLine { Id = Guid.CreateVersion7(), ComponentId = rawPlastic.Id, Quantity = 0.5m, SortOrder = 3 }
        }
        };
        var bom2 = new BomHeader
        {
            Id = Guid.CreateVersion7(),
            ProductId = semiPart.Id,
            Version = 1,
            ValidFrom = now.AddMonths(-6),
            CreatedAt = now,
            CreatedBy = "demo",
            Lines = {
            new BomLine { Id = Guid.CreateVersion7(), ComponentId = rawSteel.Id, Quantity = 1.2m, SortOrder = 1 }
        }
        };
        db.AddRange(bom1, bom2);

        // --- Depolar + Stok ---
        var wh1 = new Warehouse { Id = Guid.CreateVersion7(), Code = "DEP-01", Name = "Ana hammadde deposu", Location = "A Blok", CreatedAt = now };
        var wh2 = new Warehouse { Id = Guid.CreateVersion7(), Code = "DEP-02", Name = "Mamul deposu", Location = "B Blok", CreatedAt = now };
        db.AddRange(wh1, wh2);

        db.AddRange(
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh1.Id, ProductId = rawSteel.Id, Quantity = 420m, UnitCost = 32m },
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh1.Id, ProductId = rawPlastic.Id, Quantity = 180m, UnitCost = 18m },
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh1.Id, ProductId = rawBolt.Id, Quantity = 2500m, UnitCost = 1.5m },
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh2.Id, ProductId = semiPart.Id, Quantity = 85m, UnitCost = 45m },
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh2.Id, ProductId = finishedAssembly.Id, Quantity = 35m, UnitCost = 120m },
            new StockBalance { Id = Guid.CreateVersion7(), WarehouseId = wh2.Id, ProductId = existingProduct.Id, Quantity = 150m, UnitCost = 25m }
        );

        // Stock alerts: rawSteel 420 < 500, rawPlastic 180 < 200, semiPart 85 < 100, finishedAssembly 35 < 50

        // --- Satın Alma Siparişleri ---
        var po1 = new PurchaseOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SA-2024-001",
            SupplierId = supplier1.Id,
            OrderDate = now.AddDays(-10),
            Status = PurchaseOrderStatus.Approved,
            RequestedBy = "demo",
            CreatedAt = now,
            Lines = {
            new PurchaseOrderLine { Id = Guid.CreateVersion7(), ProductId = rawSteel.Id, Quantity = 1000m, UnitPrice = 32m, VatRate = 0.20m, SortOrder = 0 }
        }
        };
        var po2 = new PurchaseOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SA-2024-002",
            SupplierId = supplier2.Id,
            OrderDate = now.AddDays(-5),
            Status = PurchaseOrderStatus.Approved,
            RequestedBy = "demo",
            CreatedAt = now,
            Lines = {
            new PurchaseOrderLine { Id = Guid.CreateVersion7(), ProductId = rawPlastic.Id, Quantity = 500m, UnitPrice = 18m, VatRate = 0.20m, SortOrder = 0 }
        }
        };
        var po3 = new PurchaseOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SA-2024-003",
            SupplierId = supplier1.Id,
            OrderDate = now.AddDays(-30),
            Status = PurchaseOrderStatus.Completed,
            RequestedBy = "demo",
            CreatedAt = now,
            Lines = {
            new PurchaseOrderLine { Id = Guid.CreateVersion7(), ProductId = rawBolt.Id, Quantity = 5000m, UnitPrice = 1.5m, VatRate = 0.20m, ReceivedQuantity = 5000m, SortOrder = 0 }
        }
        };
        db.AddRange(po1, po2, po3);

        // --- Satış Siparişleri ---
        var so1 = new SalesOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SS-2024-001",
            CustomerId = customer1.Id,
            OrderDate = now.AddDays(-7),
            RequestedDeliveryDate = now.AddDays(14),
            Status = SalesOrderStatus.Confirmed,
            CreatedBy = "demo",
            CreatedAt = now,
            Lines = {
            new SalesOrderLine { Id = Guid.CreateVersion7(), ProductId = finishedAssembly.Id, Quantity = 100m, UnitPrice = 250m, VatRate = 0.20m, SortOrder = 0 }
        }
        };
        var so2 = new SalesOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SS-2024-002",
            CustomerId = customer2.Id,
            OrderDate = now.AddDays(-3),
            RequestedDeliveryDate = now.AddDays(21),
            Status = SalesOrderStatus.Confirmed,
            CreatedBy = "demo",
            CreatedAt = now,
            Lines = {
            new SalesOrderLine { Id = Guid.CreateVersion7(), ProductId = existingProduct.Id, Quantity = 200m, UnitPrice = 55m, VatRate = 0.20m, SortOrder = 0 },
            new SalesOrderLine { Id = Guid.CreateVersion7(), ProductId = semiPart.Id, Quantity = 50m, UnitPrice = 85m, VatRate = 0.20m, SortOrder = 1 }
        }
        };
        var so3 = new SalesOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = "SS-2024-003",
            CustomerId = customer1.Id,
            OrderDate = now.AddDays(-20),
            Status = SalesOrderStatus.PartiallyShipped,
            CreatedBy = "demo",
            CreatedAt = now,
            Lines = {
            new SalesOrderLine { Id = Guid.CreateVersion7(), ProductId = finishedAssembly.Id, Quantity = 50m, UnitPrice = 250m, VatRate = 0.20m, ShippedQuantity = 30m, SortOrder = 0 }
        }
        };
        db.AddRange(so1, so2, so3);

        // --- Üretim Emirleri ---
        var prodLine = await db.Set<ProductionLine>().FirstAsync(token);
        var prodOrder1 = new ProductionOrder { Id = Guid.CreateVersion7(), OrderNo = "UE-2024-001", ProductId = finishedAssembly.Id, SalesOrderId = so1.Id, BomHeaderId = bom1.Id, PlannedQuantity = 100m, CompletedQuantity = 0, Status = ProductionOrderStatus.Released, PlannedStart = now.AddDays(1), PlannedEnd = now.AddDays(5), CreatedBy = "demo", CreatedAt = now };
        var prodOrder2 = new ProductionOrder { Id = Guid.CreateVersion7(), OrderNo = "UE-2024-002", ProductId = semiPart.Id, BomHeaderId = bom2.Id, PlannedQuantity = 200m, CompletedQuantity = 120m, Status = ProductionOrderStatus.InProgress, PlannedStart = now.AddDays(-3), PlannedEnd = now.AddDays(2), ActualStart = now.AddDays(-3), CreatedBy = "demo", CreatedAt = now };
        var prodOrder3 = new ProductionOrder { Id = Guid.CreateVersion7(), OrderNo = "UE-2024-003", ProductId = existingProduct.Id, PlannedQuantity = 300m, CompletedQuantity = 300m, Status = ProductionOrderStatus.Completed, PlannedStart = now.AddDays(-7), PlannedEnd = now.AddDays(-4), ActualStart = now.AddDays(-7), ActualEnd = now.AddDays(-1), CreatedBy = "demo", CreatedAt = now };
        var prodOrder4 = new ProductionOrder { Id = Guid.CreateVersion7(), OrderNo = "UE-2024-004", ProductId = finishedAssembly.Id, PlannedQuantity = 50m, CompletedQuantity = 50m, Status = ProductionOrderStatus.Completed, PlannedStart = now.AddDays(-5), PlannedEnd = now.AddDays(-2), ActualStart = now.AddDays(-5), ActualEnd = now, CreatedBy = "demo", CreatedAt = now };
        db.AddRange(prodOrder1, prodOrder2, prodOrder3, prodOrder4);

        // --- ReportingShift (OEE trend) ---
        var rng = new Random(42);
        for (int i = 6; i >= 0; i--)
        {
            var d = today.AddDays(-i);
            const decimal plannedSeconds = 28800;
            var availability = .88m + (decimal)(rng.NextDouble() * .09);
            var performance = .82m + (decimal)(rng.NextDouble() * .13);
            var good = 400 + rng.Next(100);
            var scrap = rng.Next(20);
            var quality = (decimal)good / (good + scrap);
            var runSeconds = plannedSeconds * availability;
            db.Add(new ReportingShift
            {
                ShiftId = Guid.CreateVersion7(),
                LineId = prodLine.Id,
                LineCode = prodLine.Code,
                ShiftCode = "V1",
                ShiftDate = d,
                StartsAt = new DateTimeOffset(d.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(3)),
                EndsAt = new DateTimeOffset(d.ToDateTime(new TimeOnly(16, 0)), TimeSpan.FromHours(3)),
                CalculatedAt = now,
                RefreshStartedAt = now,
                PlannedSeconds = plannedSeconds,
                RunSeconds = runSeconds,
                DowntimeSeconds = plannedSeconds - runSeconds,
                GoodQuantity = good,
                ScrapQuantity = scrap,
                Availability = availability,
                Performance = performance,
                Quality = quality,
                PieceQuality = quality,
                Oee = availability * performance * quality
            });
        }

        // --- Banka Hesapları ---
        var bank1 = new BankAccount { Id = Guid.CreateVersion7(), Code = "BNK-001", BankName = "İş Bankası", BranchName = "Nilüfer", AccountNumber = "12345678", Iban = "TR12 0006 4000 0011 2345 6789 00", Currency = "TRY", Balance = 450_000m, CreatedAt = now };
        var bank2 = new BankAccount { Id = Guid.CreateVersion7(), Code = "BNK-002", BankName = "Garanti BBVA", BranchName = "OSB", AccountNumber = "87654321", Iban = "TR98 0006 2000 0088 7654 3210 00", Currency = "TRY", Balance = 120_000m, CreatedAt = now };
        db.AddRange(bank1, bank2);

        // --- Ödemeler ---
        db.AddRange(
            new Payment { Id = Guid.CreateVersion7(), PaymentNo = "TAH-20241201-0001", AccountId = cari1.Id, Direction = PaymentDirection.Incoming, Method = PaymentMethod.BankTransfer, Amount = 30_000m, PaymentDate = now.AddDays(-10), Description = "Müşteri tahsilatı", BankAccountId = bank1.Id, CreatedBy = "demo", CreatedAt = now },
            new Payment { Id = Guid.CreateVersion7(), PaymentNo = "ODE-20241201-0001", AccountId = cari3.Id, Direction = PaymentDirection.Outgoing, Method = PaymentMethod.BankTransfer, Amount = 45_000m, PaymentDate = now.AddDays(-8), Description = "Tedarikçi ödemesi", BankAccountId = bank1.Id, CreatedBy = "demo", CreatedAt = now },
            new Payment { Id = Guid.CreateVersion7(), PaymentNo = "TAH-20241205-0001", AccountId = cari2.Id, Direction = PaymentDirection.Incoming, Method = PaymentMethod.Check, Amount = 25_000m, PaymentDate = now.AddDays(-5), Description = "Çek tahsilatı", CheckNumber = "CEK-001", CheckDueDate = now.AddDays(30), CheckStatus = Domain.CheckStatus.InPortfolio, CreatedBy = "demo", CreatedAt = now }
        );

        // --- Banka Hareketleri ---
        db.AddRange(
            new BankTransaction { Id = Guid.CreateVersion7(), BankAccountId = bank1.Id, Type = BankMovementType.Deposit, Amount = 30_000m, Description = "Müşteri tahsilatı", CreatedAt = now.AddDays(-10) },
            new BankTransaction { Id = Guid.CreateVersion7(), BankAccountId = bank1.Id, Type = BankMovementType.Withdrawal, Amount = 45_000m, Description = "Tedarikçi ödemesi", CreatedAt = now.AddDays(-8) },
            new BankTransaction { Id = Guid.CreateVersion7(), BankAccountId = bank2.Id, Type = BankMovementType.Deposit, Amount = 15_000m, Description = "Havale gelişi", CreatedAt = now.AddDays(-3) }
        );

        await db.SaveChangesAsync(token);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
