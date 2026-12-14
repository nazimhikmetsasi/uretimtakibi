using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public record CompanySummary(Guid Id, string Code, string Title, CompanyType Type, string? City, string? Phone, bool IsActive, decimal Balance,
    Guid? AccountId = null, bool HasAccount = false);
public record CompanyDetail(Guid Id, string Code, string Title, CompanyType Type, string? TaxOffice, string? TaxNumber,
    string? Address, string? City, string? Phone, string? Email, string? Notes, bool IsActive,
    IReadOnlyList<ContactItem> Contacts, decimal DebitTotal, decimal CreditTotal, decimal Balance,
    IReadOnlyList<TransactionItem> RecentTransactions)
{
    public string? District { get; init; }
}
public record ContactItem(Guid Id, string FullName, string? Title, string? Phone, string? Email, bool IsPrimary);
public record TransactionItem(Guid Id, CariTransactionType Type, string Description, decimal Debit, decimal Credit,
    DateTimeOffset TransactionDate, DateTimeOffset? DueDate, string? ReferenceNumber);
public record SaveCompany(string Code, string Title, CompanyType Type, string? TaxOffice, string? TaxNumber,
    string? Address, string? City, string? Phone, string? Email, string? Notes)
{
    public string? District { get; init; }
}
public record SaveContact(string FullName, string? Title, string? Phone, string? Email, bool IsPrimary);

public interface ICompanyRepository
{
    Task<IReadOnlyList<Company>> ListAsync(string? search, CompanyType? typeFilter, CancellationToken token);
    Task<Company?> GetAsync(Guid id, CancellationToken token);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token);
    Task AddAsync(Company company, CancellationToken token);
    Task SaveAsync(CancellationToken token);
    Task RemoveContactAsync(CompanyContact contact, CancellationToken token);
}

public sealed class CompanyService(ICompanyRepository repository, TimeProvider clock)
{
    public const int MaxCodeLength = 20;
    public const int MaxTitleLength = 200;
    public const int MaxDistrictLength = 80;

    public async Task<IReadOnlyList<CompanySummary>> ListAsync(string? search = null, CompanyType? typeFilter = null, CancellationToken token = default)
    {
        var companies = await repository.ListAsync(search, typeFilter, token);
        return companies.Select(c => new CompanySummary(
            c.Id, c.Code, c.Title, c.Type, c.City, c.Phone, c.IsActive,
            c.Account?.Balance ?? 0m, c.Account?.Id, c.Account is not null)).ToArray();
    }

    public async Task<CompanyDetail?> GetAsync(Guid id, CancellationToken token = default)
    {
        var c = await repository.GetAsync(id, token);
        if (c is null) return null;
        var account = c.Account;
        return new CompanyDetail(c.Id, c.Code, c.Title, c.Type, c.TaxOffice, c.TaxNumber,
            c.Address, c.City, c.Phone, c.Email, c.Notes, c.IsActive,
            c.Contacts.Select(ct => new ContactItem(ct.Id, ct.FullName, ct.Title, ct.Phone, ct.Email, ct.IsPrimary)).ToArray(),
            account?.DebitTotal ?? 0m, account?.CreditTotal ?? 0m, account?.Balance ?? 0m,
            account?.Transactions.OrderByDescending(t => t.TransactionDate).Take(20)
                .Select(t => new TransactionItem(t.Id, t.Type, t.Description, t.Debit, t.Credit, t.TransactionDate, t.DueDate, t.ReferenceNumber))
                .ToArray() ?? [])
        { District = c.District };
    }

    public async Task<Guid> CreateAsync(SaveCompany input, CancellationToken token = default)
    {
        Validate(input);
        if (await repository.CodeExistsAsync(input.Code.Trim(), null, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' kodu zaten kullanılıyor.");

        var company = new Company
        {
            Id = Guid.CreateVersion7(),
            Code = input.Code.Trim(),
            Title = input.Title.Trim(),
            Type = input.Type,
            TaxOffice = input.TaxOffice?.Trim(),
            TaxNumber = input.TaxNumber?.Trim(),
            Address = input.Address?.Trim(),
            City = input.City?.Trim(),
            District = input.District?.Trim(),
            Phone = input.Phone?.Trim(),
            Email = input.Email?.Trim(),
            Notes = input.Notes?.Trim(),
            CreatedAt = clock.GetUtcNow()
        };
        company.Account = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = company.Id };
        await repository.AddAsync(company, token);
        await repository.SaveAsync(token);
        return company.Id;
    }

    public async Task UpdateAsync(Guid id, SaveCompany input, CancellationToken token = default)
    {
        Validate(input);
        var company = await repository.GetAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Firma bulunamadı.");
        if (await repository.CodeExistsAsync(input.Code.Trim(), id, token))
            throw new ProductionRuleException(ProductionError.Conflict, $"'{input.Code}' kodu zaten kullanılıyor.");

        company.Code = input.Code.Trim();
        company.Title = input.Title.Trim();
        company.Type = input.Type;
        company.TaxOffice = input.TaxOffice?.Trim();
        company.TaxNumber = input.TaxNumber?.Trim();
        company.Address = input.Address?.Trim();
        company.City = input.City?.Trim();
        company.District = input.District?.Trim();
        company.Phone = input.Phone?.Trim();
        company.Email = input.Email?.Trim();
        company.Notes = input.Notes?.Trim();
        company.UpdatedAt = clock.GetUtcNow();
        await repository.SaveAsync(token);
    }

    public async Task SetActiveAsync(Guid id, bool active, CancellationToken token = default)
    {
        var company = await repository.GetAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Firma bulunamadı.");
        company.IsActive = active;
        company.UpdatedAt = clock.GetUtcNow();
        await repository.SaveAsync(token);
    }

    public async Task AddContactAsync(Guid companyId, SaveContact input, CancellationToken token = default)
    {
        var company = await repository.GetAsync(companyId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Firma bulunamadı.");
        if (string.IsNullOrWhiteSpace(input.FullName))
            throw new ProductionRuleException(ProductionError.InvalidReason, "Ad soyad zorunlu.");

        company.Contacts.Add(new CompanyContact
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            FullName = input.FullName.Trim(),
            Title = input.Title?.Trim(),
            Phone = input.Phone?.Trim(),
            Email = input.Email?.Trim(),
            IsPrimary = input.IsPrimary
        });
        await repository.SaveAsync(token);
    }

    public async Task RemoveContactAsync(Guid companyId, Guid contactId, CancellationToken token = default)
    {
        var company = await repository.GetAsync(companyId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Firma bulunamadı.");
        var contact = company.Contacts.FirstOrDefault(c => c.Id == contactId)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Yetkili bulunamadı.");
        await repository.RemoveContactAsync(contact, token);
        await repository.SaveAsync(token);
    }

    static void Validate(SaveCompany input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || input.Code.Trim().Length > MaxCodeLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Firma kodu 1-{MaxCodeLength} karakter olmalı.");
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > MaxTitleLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Firma ünvanı 1-{MaxTitleLength} karakter olmalı.");
        if (input.District?.Trim().Length > MaxDistrictLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"İlçe en fazla {MaxDistrictLength} karakter olmalı.");
        if (!Enum.IsDefined(input.Type))
            throw new ProductionRuleException(ProductionError.InvalidReason, "Geçersiz firma tipi.");
    }
}
