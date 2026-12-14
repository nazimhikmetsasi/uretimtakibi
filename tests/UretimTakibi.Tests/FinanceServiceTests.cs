using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class FinanceServiceTests
{
    private readonly InMemoryFinanceRepository _repo = new();
    private readonly FinanceService _service;
    private readonly Guid _accountId;
    private readonly Guid _bankId;

    public FinanceServiceTests()
    {
        _service = new FinanceService(_repo, TimeProvider.System);
        _accountId = _repo.SeedCariAccount();
        _bankId = _repo.SeedBankAccount();
    }

    [Fact]
    public async Task CreatePayment_incoming_updates_cari_credit()
    {
        var result = await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Incoming, PaymentMethod.BankTransfer,
                1000m, DateTimeOffset.UtcNow, "Test tahsilat", _bankId, null, null),
            "test", TestContext.Current.CancellationToken);

        Assert.StartsWith("TAH-", result.PaymentNo);
        Assert.Equal(1000m, result.Amount);

        var account = _repo.GetAccount(_accountId);
        Assert.Equal(1000m, account!.CreditTotal);
    }

    [Fact]
    public async Task CreatePayment_outgoing_updates_cari_debit()
    {
        var result = await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Outgoing, PaymentMethod.Cash,
                500m, DateTimeOffset.UtcNow, "Test ödeme", null, null, null),
            "test", TestContext.Current.CancellationToken);

        Assert.StartsWith("ODE-", result.PaymentNo);
        var account = _repo.GetAccount(_accountId);
        Assert.Equal(500m, account!.DebitTotal);
    }

    [Fact]
    public async Task CreatePayment_with_bank_updates_bank_balance()
    {
        await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Incoming, PaymentMethod.BankTransfer,
                2000m, DateTimeOffset.UtcNow, null, _bankId, null, null),
            "test", TestContext.Current.CancellationToken);

        var bank = _repo.GetBank(_bankId);
        Assert.Equal(2000m, bank!.Balance);
    }

    [Fact]
    public async Task CreatePayment_zero_amount_throws()
    {
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreatePaymentAsync(
                new SavePayment(_accountId, PaymentDirection.Incoming, PaymentMethod.Cash,
                    0m, DateTimeOffset.UtcNow, null, null, null, null),
                "test", TestContext.Current.CancellationToken));
        Assert.Equal(ProductionError.InvalidInput, ex.Error);
    }

    [Fact]
    public async Task CreatePayment_check_sets_portfolio_status()
    {
        var result = await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Incoming, PaymentMethod.Check,
                3000m, DateTimeOffset.UtcNow, null, null, "CHK-001", DateTimeOffset.UtcNow.AddDays(30)),
            "test", TestContext.Current.CancellationToken);

        Assert.Equal(CheckStatus.InPortfolio, result.CheckStatus);
    }

    [Fact]
    public async Task CreateBankAccount_duplicate_code_throws()
    {
        await _service.CreateBankAccountAsync(
            new SaveBankAccount("BNK-NEW", "Test Bank", null, "1234", null, null),
            TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateBankAccountAsync(
                new SaveBankAccount("BNK-NEW", "Test Bank 2", null, "5678", null, null),
                TestContext.Current.CancellationToken));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task CariExtre_returns_running_balance()
    {
        await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Outgoing, PaymentMethod.Cash,
                100m, DateTimeOffset.UtcNow, "Ödeme 1", null, null, null),
            "test", TestContext.Current.CancellationToken);
        await _service.CreatePaymentAsync(
            new SavePayment(_accountId, PaymentDirection.Incoming, PaymentMethod.Cash,
                50m, DateTimeOffset.UtcNow, "Tahsilat 1", null, null, null),
            "test", TestContext.Current.CancellationToken);

        var ekstre = await _service.GetCariExtreAsync(_accountId, null, null, TestContext.Current.CancellationToken);
        Assert.Equal(2, ekstre.Count);
        Assert.Equal(100m, ekstre[0].RunningBalance);
        Assert.Equal(50m, ekstre[1].RunningBalance);
    }
}

internal sealed class InMemoryFinanceRepository : IFinanceRepository
{
    private readonly List<Payment> _payments = [];
    private readonly List<BankAccount> _banks = [];
    private readonly List<BankTransaction> _bankTxs = [];
    private readonly List<CariAccount> _accounts = [];
    private readonly List<CariTransaction> _cariTxs = [];
    private int _paymentSeq;

    public CariAccount? GetAccount(Guid id) => _accounts.FirstOrDefault(a => a.Id == id);
    public BankAccount? GetBank(Guid id) => _banks.FirstOrDefault(b => b.Id == id);

    public Guid SeedCariAccount()
    {
        var companyId = Guid.CreateVersion7();
        var company = new Company { Id = companyId, Code = "FRM-001", Title = "Test Firma" };
        var account = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = companyId };
        typeof(CariAccount).GetProperty("Company")!.SetValue(account, company);
        _accounts.Add(account);
        return account.Id;
    }

    public Guid SeedBankAccount()
    {
        var bank = new BankAccount
        {
            Id = Guid.CreateVersion7(),
            Code = "BNK-001",
            BankName = "Test Bankası",
            AccountNumber = "TR001234",
            CreatedAt = DateTimeOffset.UtcNow
        };
        _banks.Add(bank);
        return bank.Id;
    }

    public Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid? accountId, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<Payment>>(
            _payments.Where(p => !accountId.HasValue || p.AccountId == accountId).ToList());

    public Task<Payment?> GetPaymentAsync(Guid id, CancellationToken token)
    {
        var p = _payments.FirstOrDefault(p => p.Id == id);
        return Task.FromResult(p);
    }

    public Task AddPaymentAsync(Payment payment, CancellationToken token)
    {
        var account = _accounts.FirstOrDefault(a => a.Id == payment.AccountId);
        if (account is not null)
            typeof(Payment).GetProperty("Account")!.SetValue(payment, account);
        if (payment.BankAccountId.HasValue)
        {
            var bank = _banks.FirstOrDefault(b => b.Id == payment.BankAccountId.Value);
            if (bank is not null) payment.BankAccount = bank;
        }
        _payments.Add(payment);
        return Task.CompletedTask;
    }

    public Task<int> GetNextPaymentSeqAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_paymentSeq);

    public Task<IReadOnlyList<BankAccount>> ListBankAccountsAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<BankAccount>>(_banks);

    public Task<BankAccount?> GetBankAccountAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_banks.FirstOrDefault(b => b.Id == id));

    public Task AddBankAccountAsync(BankAccount account, CancellationToken token)
    { _banks.Add(account); return Task.CompletedTask; }

    public Task<bool> BankAccountCodeExistsAsync(string code, Guid? excludeId, CancellationToken token) =>
        Task.FromResult(_banks.Any(b => b.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
            && b.Id != (excludeId ?? Guid.Empty)));

    public Task<IReadOnlyList<BankTransaction>> ListBankTransactionsAsync(Guid bankAccountId, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<BankTransaction>>(
            _bankTxs.Where(t => t.BankAccountId == bankAccountId).ToList());

    public Task AddBankTransactionAsync(BankTransaction transaction, CancellationToken token)
    {
        var bank = _banks.FirstOrDefault(b => b.Id == transaction.BankAccountId);
        if (bank is not null)
            typeof(BankTransaction).GetProperty("BankAccount")!.SetValue(transaction, bank);
        _bankTxs.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<CariAccount?> GetCariAccountAsync(Guid accountId, CancellationToken token) =>
        Task.FromResult(_accounts.FirstOrDefault(a => a.Id == accountId));

    public Task<IReadOnlyList<CariTransaction>> ListCariTransactionsAsync(Guid accountId,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken token)
    {
        var q = _cariTxs.Where(t => t.AccountId == accountId);
        if (from.HasValue) q = q.Where(t => t.TransactionDate >= from.Value);
        if (to.HasValue) q = q.Where(t => t.TransactionDate <= to.Value);
        return Task.FromResult<IReadOnlyList<CariTransaction>>(q.ToList());
    }

    public Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token)
    { _cariTxs.Add(transaction); return Task.CompletedTask; }

    public Task<IReadOnlyList<CariTransaction>> GetOverdueTransactionsAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<CariTransaction>>(
            _cariTxs.Where(t => t.DueDate.HasValue && t.DueDate < DateTimeOffset.UtcNow).ToList());

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
