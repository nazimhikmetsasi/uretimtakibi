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
        foreach (var (name, role) in new[] { ("operator", ProductionRoles.Operator), ("kalite", ProductionRoles.Quality), ("vardiya", ProductionRoles.Supervisor), ("satis", ProductionRoles.Sales) })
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
        var existingShift = await database.WorkOrders.Where(order => order.Number == "UE-024")
            .Select(order => (Guid?)order.ShiftId).SingleOrDefaultAsync(cancellationToken);
        if (existingShift is { } shiftId)
        {
            if (!await database.Set<ShiftSupervisor>().AnyAsync(
                    assignment => assignment.ShiftId == shiftId && assignment.UserId == supervisor.Id, cancellationToken))
            {
                database.Add(new ShiftSupervisor { ShiftId = shiftId, UserId = supervisor.Id });
                await database.SaveChangesAsync(cancellationToken);
            }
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
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
