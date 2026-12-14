using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record PaymentSummary(Guid Id, string PaymentNo, string CompanyTitle, PaymentDirection Direction,
    PaymentMethod Method, decimal Amount, DateTimeOffset PaymentDate, CheckStatus? CheckStatus);
public sealed record PaymentDetail(Guid Id, string PaymentNo, Guid AccountId, string CompanyTitle,
    PaymentDirection Direction, PaymentMethod Method, decimal Amount, DateTimeOffset PaymentDate,
    string? Description, Guid? BankAccountId, string? BankName,
    string? CheckNumber, DateTimeOffset? CheckDueDate, CheckStatus? CheckStatus,
    string CreatedBy, DateTimeOffset CreatedAt);
public sealed record SavePayment(Guid AccountId, PaymentDirection Direction, PaymentMethod Method,
    decimal Amount, DateTimeOffset PaymentDate, string? Description,
    Guid? BankAccountId, string? CheckNumber, DateTimeOffset? CheckDueDate);
public sealed record BankAccountSummary(Guid Id, string Code, string BankName, string? BranchName,
    string AccountNumber, string? Iban, string? Currency, decimal Balance, bool IsActive);
public sealed record SaveBankAccount(string Code, string BankName, string? BranchName,
    string AccountNumber, string? Iban, string? Currency);
public sealed record BankTransactionSummary(Guid Id, string BankName, BankMovementType Type,
    decimal Amount, string Description, DateTimeOffset TransactionDate, string? ReferenceNumber);
public sealed record CariExtreItem(DateTimeOffset Date, string Description, CariTransactionType Type,
    decimal Debit, decimal Credit, decimal RunningBalance);
public sealed record OverdueItem(Guid AccountId, string CompanyTitle, decimal Amount, DateTimeOffset DueDate, int DaysOverdue);

public interface IFinanceRepository
{
    Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid? accountId, CancellationToken token);
    Task<Payment?> GetPaymentAsync(Guid id, CancellationToken token);
    Task AddPaymentAsync(Payment payment, CancellationToken token);
    Task<int> GetNextPaymentSeqAsync(DateTimeOffset date, CancellationToken token);

    Task<IReadOnlyList<BankAccount>> ListBankAccountsAsync(CancellationToken token);
    Task<BankAccount?> GetBankAccountAsync(Guid id, CancellationToken token);
    Task AddBankAccountAsync(BankAccount account, CancellationToken token);
    Task<bool> BankAccountCodeExistsAsync(string code, Guid? excludeId, CancellationToken token);

    Task<IReadOnlyList<BankTransaction>> ListBankTransactionsAsync(Guid bankAccountId, CancellationToken token);
    Task AddBankTransactionAsync(BankTransaction transaction, CancellationToken token);

    Task<CariAccount?> GetCariAccountAsync(Guid accountId, CancellationToken token);
    Task<IReadOnlyList<CariTransaction>> ListCariTransactionsAsync(Guid accountId,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken token);
    Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token);
    Task<IReadOnlyList<CariTransaction>> GetOverdueTransactionsAsync(CancellationToken token);

    Task SaveAsync(CancellationToken token);
}

public sealed class FinanceService(IFinanceRepository repo, TimeProvider time)
{
    // --- Payments ---

    public async Task<IReadOnlyList<PaymentSummary>> ListPaymentsAsync(Guid? accountId, CancellationToken token = default)
    {
        var list = await repo.ListPaymentsAsync(accountId, token);
        return list.Select(p => new PaymentSummary(p.Id, p.PaymentNo,
            p.Account.Company.Title, p.Direction, p.Method, p.Amount, p.PaymentDate, p.CheckStatus)).ToList();
    }

    public async Task<PaymentDetail?> GetPaymentAsync(Guid id, CancellationToken token = default)
    {
        var p = await repo.GetPaymentAsync(id, token);
        if (p is null) return null;
        return new PaymentDetail(p.Id, p.PaymentNo, p.AccountId, p.Account.Company.Title,
            p.Direction, p.Method, p.Amount, p.PaymentDate, p.Description,
            p.BankAccountId, p.BankAccount?.BankName,
            p.CheckNumber, p.CheckDueDate, p.CheckStatus,
            p.CreatedBy, p.CreatedAt);
    }

    public async Task<PaymentDetail> CreatePaymentAsync(SavePayment input, string createdBy, CancellationToken token = default)
    {
        if (input.Amount <= 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Tutar sıfırdan büyük olmalıdır.");

        var account = await repo.GetCariAccountAsync(input.AccountId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Cari hesap bulunamadı.");

        var now = time.GetUtcNow();
        var seq = await repo.GetNextPaymentSeqAsync(now, token);
        var prefix = input.Direction == PaymentDirection.Incoming ? "TAH" : "ODE";

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            PaymentNo = $"{prefix}-{now:yyyyMMdd}-{seq:D4}",
            AccountId = input.AccountId,
            Direction = input.Direction,
            Method = input.Method,
            Amount = input.Amount,
            PaymentDate = input.PaymentDate,
            Description = input.Description,
            BankAccountId = input.BankAccountId,
            CheckNumber = input.CheckNumber,
            CheckDueDate = input.CheckDueDate,
            CheckStatus = input.Method is PaymentMethod.Check or PaymentMethod.Promissory
                ? Domain.CheckStatus.InPortfolio : null,
            CreatedBy = createdBy,
            CreatedAt = now
        };

        await repo.AddPaymentAsync(payment, token);

        var cariTx = new CariTransaction
        {
            Id = Guid.CreateVersion7(),
            AccountId = input.AccountId,
            Type = input.Direction == PaymentDirection.Incoming
                ? CariTransactionType.Collection
                : CariTransactionType.Payment,
            Description = $"{prefix} {payment.PaymentNo}",
            Debit = input.Direction == PaymentDirection.Outgoing ? input.Amount : 0,
            Credit = input.Direction == PaymentDirection.Incoming ? input.Amount : 0,
            TransactionDate = input.PaymentDate,
            ReferenceNumber = payment.PaymentNo,
            ReferenceId = payment.Id,
            CreatedAt = now
        };
        await repo.AddCariTransactionAsync(cariTx, token);

        if (input.Direction == PaymentDirection.Incoming)
            account.CreditTotal += input.Amount;
        else
            account.DebitTotal += input.Amount;

        if (input.BankAccountId.HasValue)
        {
            var bank = await repo.GetBankAccountAsync(input.BankAccountId.Value, token)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Banka hesabı bulunamadı.");

            var bankTx = new BankTransaction
            {
                Id = Guid.CreateVersion7(),
                BankAccountId = bank.Id,
                Type = input.Direction == PaymentDirection.Incoming
                    ? BankMovementType.Deposit : BankMovementType.Withdrawal,
                Amount = input.Amount,
                Description = $"{prefix} {payment.PaymentNo}",
                TransactionDate = input.PaymentDate,
                ReferenceNumber = payment.PaymentNo,
                PaymentId = payment.Id,
                CreatedAt = now
            };
            await repo.AddBankTransactionAsync(bankTx, token);

            bank.Balance += input.Direction == PaymentDirection.Incoming ? input.Amount : -input.Amount;
        }

        await repo.SaveAsync(token);

        return (await GetPaymentAsync(payment.Id, token))!;
    }

    public async Task UpdateCheckStatusAsync(Guid paymentId, CheckStatus newStatus, CancellationToken token = default)
    {
        var payment = await repo.GetPaymentAsync(paymentId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Ödeme bulunamadı.");

        if (payment.Method is not (PaymentMethod.Check or PaymentMethod.Promissory))
            throw new ProductionRuleException(ProductionError.InvalidInput, "Bu ödeme çek/senet değil.");

        payment.CheckStatus = newStatus;
        await repo.SaveAsync(token);
    }

    // --- Bank Accounts ---

    public async Task<IReadOnlyList<BankAccountSummary>> ListBankAccountsAsync(CancellationToken token = default)
    {
        var list = await repo.ListBankAccountsAsync(token);
        return list.Select(b => new BankAccountSummary(b.Id, b.Code, b.BankName, b.BranchName,
            b.AccountNumber, b.Iban, b.Currency, b.Balance, b.IsActive)).ToList();
    }

    public async Task<BankAccountSummary> CreateBankAccountAsync(SaveBankAccount input, CancellationToken token = default)
    {
        if (await repo.BankAccountCodeExistsAsync(input.Code, null, token))
            throw new ProductionRuleException(ProductionError.Conflict, "Bu kodla banka hesabı zaten var.");

        var bank = new BankAccount
        {
            Id = Guid.CreateVersion7(),
            Code = input.Code,
            BankName = input.BankName,
            BranchName = input.BranchName,
            AccountNumber = input.AccountNumber,
            Iban = input.Iban,
            Currency = input.Currency ?? "TRY",
            CreatedAt = time.GetUtcNow()
        };
        await repo.AddBankAccountAsync(bank, token);
        await repo.SaveAsync(token);

        return new BankAccountSummary(bank.Id, bank.Code, bank.BankName, bank.BranchName,
            bank.AccountNumber, bank.Iban, bank.Currency, bank.Balance, bank.IsActive);
    }

    public async Task<IReadOnlyList<BankTransactionSummary>> ListBankTransactionsAsync(Guid bankAccountId, CancellationToken token = default)
    {
        var list = await repo.ListBankTransactionsAsync(bankAccountId, token);
        return list.Select(t => new BankTransactionSummary(t.Id, t.BankAccount.BankName, t.Type,
            t.Amount, t.Description, t.TransactionDate, t.ReferenceNumber)).ToList();
    }

    // --- Cari Ekstre ---

    public async Task<IReadOnlyList<CariExtreItem>> GetCariExtreAsync(Guid accountId,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken token = default)
    {
        var txs = await repo.ListCariTransactionsAsync(accountId, from, to, token);
        var result = new List<CariExtreItem>();
        decimal running = 0;
        foreach (var tx in txs.OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt))
        {
            running += tx.Debit - tx.Credit;
            result.Add(new CariExtreItem(tx.TransactionDate, tx.Description, tx.Type,
                tx.Debit, tx.Credit, running));
        }
        return result;
    }

    // --- Vade Takibi ---

    public async Task<IReadOnlyList<OverdueItem>> GetOverdueItemsAsync(CancellationToken token = default)
    {
        var now = time.GetUtcNow();
        var txs = await repo.GetOverdueTransactionsAsync(token);
        return txs.Select(t => new OverdueItem(
            t.AccountId,
            t.Description,
            t.Debit > 0 ? t.Debit : t.Credit,
            t.DueDate!.Value,
            (int)(now - t.DueDate.Value).TotalDays
        )).ToList();
    }
}
