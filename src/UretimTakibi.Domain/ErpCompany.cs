namespace UretimTakibi.Domain;

public enum CompanyType { Customer = 1, Supplier = 2, Both = 3 }

public sealed class Company
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string Title { get; set; }
    public CompanyType Type { get; set; }
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? UpdatedAt { get; set; }

    public List<CompanyContact> Contacts { get; init; } = [];
    public CariAccount? Account { get; set; }
}

public sealed class CompanyContact
{
    public Guid Id { get; init; }
    public Guid CompanyId { get; init; }
    public required string FullName { get; set; }
    public string? Title { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class CariAccount
{
    public Guid Id { get; init; }
    public Guid CompanyId { get; init; }
    public Company Company { get; init; } = null!;
    public decimal DebitTotal { get; set; }
    public decimal CreditTotal { get; set; }
    public decimal Balance => DebitTotal - CreditTotal;
    public List<CariTransaction> Transactions { get; init; } = [];
}

public enum CariTransactionType
{
    InvoiceDebit = 1,
    InvoiceCredit = 2,
    Payment = 3,
    Collection = 4,
    Manual = 5
}

public sealed class CariTransaction
{
    public Guid Id { get; init; }
    public Guid AccountId { get; init; }
    public CariTransactionType Type { get; set; }
    public required string Description { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public DateTimeOffset TransactionDate { get; set; }
    public DateTimeOffset? DueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public Guid? ReferenceId { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}
