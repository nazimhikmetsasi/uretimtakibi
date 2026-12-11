using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class CompanyServiceTests
{
    private readonly InMemoryCompanyRepository _repo = new();
    private readonly CompanyService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public CompanyServiceTests() => _service = new CompanyService(_repo, TimeProvider.System);

    [Fact]
    public async Task CreateAndGet()
    {
        var id = await _service.CreateAsync(new SaveCompany("FRM-001", "Test A.Ş.", CompanyType.Customer,
            null, null, null, "İstanbul", "555-0001", null, null), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.NotNull(detail);
        Assert.Equal("FRM-001", detail.Code);
        Assert.Equal("Test A.Ş.", detail.Title);
        Assert.Equal(CompanyType.Customer, detail.Type);
        Assert.Equal(0m, detail.Balance);
    }

    [Fact]
    public async Task DuplicateCodeThrows()
    {
        await _service.CreateAsync(new SaveCompany("DUP", "Firma 1", CompanyType.Supplier, null, null, null, null, null, null, null), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveCompany("DUP", "Firma 2", CompanyType.Customer, null, null, null, null, null, null, null), Token));
        Assert.Contains("DUP", ex.Message);
    }

    [Fact]
    public async Task UpdateChangesTitle()
    {
        var id = await _service.CreateAsync(new SaveCompany("UPD", "Eski", CompanyType.Customer, null, null, null, null, null, null, null), Token);
        await _service.UpdateAsync(id, new SaveCompany("UPD", "Yeni", CompanyType.Supplier, null, null, null, null, null, null, null), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.Equal("Yeni", detail!.Title);
        Assert.Equal(CompanyType.Supplier, detail.Type);
    }

    [Fact]
    public async Task AddAndRemoveContact()
    {
        var id = await _service.CreateAsync(new SaveCompany("CON", "Firma", CompanyType.Both, null, null, null, null, null, null, null), Token);
        await _service.AddContactAsync(id, new SaveContact("Ali Veli", "Müdür", "555", "ali@test.com", true), Token);
        var detail = await _service.GetAsync(id, Token);
        Assert.Single(detail!.Contacts);
        Assert.Equal("Ali Veli", detail.Contacts[0].FullName);

        await _service.RemoveContactAsync(id, detail.Contacts[0].Id, Token);
        detail = await _service.GetAsync(id, Token);
        Assert.Empty(detail!.Contacts);
    }

    [Fact]
    public async Task EmptyCodeThrows()
    {
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveCompany("", "Title", CompanyType.Customer, null, null, null, null, null, null, null), Token));
    }
}

internal sealed class InMemoryCompanyRepository : ICompanyRepository
{
    private readonly List<Company> _companies = [];

    public Task<IReadOnlyList<Company>> ListAsync(string? search, CompanyType? typeFilter, CancellationToken token)
    {
        IEnumerable<Company> q = _companies;
        if (typeFilter is not null) q = q.Where(c => c.Type == typeFilter || c.Type == CompanyType.Both);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(c => c.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                           || c.Title.Contains(search, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<Company>>(q.ToList());
    }

    public Task<Company?> GetAsync(Guid id, CancellationToken token)
        => Task.FromResult(_companies.SingleOrDefault(c => c.Id == id));

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => Task.FromResult(_companies.Any(c => c.Code == code && (excludeId is null || c.Id != excludeId)));

    public Task AddAsync(Company company, CancellationToken token) { _companies.Add(company); return Task.CompletedTask; }
    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
    public Task RemoveContactAsync(CompanyContact contact, CancellationToken token)
    {
        var company = _companies.Single(c => c.Contacts.Contains(contact));
        company.Contacts.Remove(contact);
        return Task.CompletedTask;
    }
}
