namespace UretimTakibi.Domain;

public enum PaymentDirection { Incoming = 1, Outgoing = 2 }
public enum PaymentMethod { Cash = 1, BankTransfer = 2, Check = 3, Promissory = 4 }
public enum CheckStatus { InPortfolio = 1, InCollection = 2, Collected = 3, Bounced = 4 }
public enum BankMovementType { Deposit = 1, Withdrawal = 2, Transfer = 3 }

public sealed class Payment
{
    public Guid Id { get; init; }
    public required string PaymentNo { get; set; }
    public Guid AccountId { get; init; }
    public CariAccount Account { get; set; } = null!;
    public PaymentDirection Direction { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset PaymentDate { get; set; }
    public string? Description { get; set; }

    public Guid? BankAccountId { get; set; }
    public BankAccount? BankAccount { get; set; }

    public string? CheckNumber { get; set; }
    public DateTimeOffset? CheckDueDate { get; set; }
    public CheckStatus? CheckStatus { get; set; }

    public string CreatedBy { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class BankAccount
{
    public Guid Id { get; init; }
    public required string Code { get; set; }
    public required string BankName { get; set; }
    public string? BranchName { get; set; }
    public required string AccountNumber { get; set; }
    public string? Iban { get; set; }
    public string? Currency { get; set; } = "TRY";
    public decimal Balance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }

    public List<BankTransaction> Transactions { get; init; } = [];
}

public sealed class BankTransaction
{
    public Guid Id { get; init; }
    public Guid BankAccountId { get; init; }
    public BankAccount BankAccount { get; set; } = null!;
    public BankMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public required string Description { get; set; }
    public DateTimeOffset TransactionDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public Guid? PaymentId { get; set; }
    public Payment? Payment { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}
