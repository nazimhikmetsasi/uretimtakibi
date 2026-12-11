using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlCompanyRepository(ProductionDbContext database) : ICompanyRepository
{
    public async Task<IReadOnlyList<Company>> ListAsync(string? search, CompanyType? typeFilter, CancellationToken token)
    {
        var query = database.Set<Company>().Include(c => c.Account).AsNoTracking().AsQueryable();
        if (typeFilter is not null)
            query = query.Where(c => c.Type == typeFilter || c.Type == CompanyType.Both);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Code.Contains(search) || c.Title.Contains(search) || (c.City != null && c.City.Contains(search)));
        return await query.OrderBy(c => c.Code).ToListAsync(token);
    }

    public Task<Company?> GetAsync(Guid id, CancellationToken token)
        => database.Set<Company>()
            .Include(c => c.Contacts.OrderByDescending(ct => ct.IsPrimary).ThenBy(ct => ct.FullName))
            .Include(c => c.Account)!.ThenInclude(a => a!.Transactions.OrderByDescending(t => t.TransactionDate).Take(20))
            .SingleOrDefaultAsync(c => c.Id == id, token);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => excludeId is null
            ? database.Set<Company>().AnyAsync(c => c.Code == code, token)
            : database.Set<Company>().AnyAsync(c => c.Code == code && c.Id != excludeId, token);

    public async Task AddAsync(Company company, CancellationToken token)
        => await database.Set<Company>().AddAsync(company, token);

    public Task SaveAsync(CancellationToken token)
        => database.SaveChangesAsync(token);

    public Task RemoveContactAsync(CompanyContact contact, CancellationToken token)
    {
        database.Set<CompanyContact>().Remove(contact);
        return Task.CompletedTask;
    }
}
