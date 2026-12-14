using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlFinanceRepository(ProductionDbContext db) : IFinanceRepository
{
    public async Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid? accountId, CancellationToken token)
    {
        var q = db.Set<Payment>()
            .Include(p => p.Account).ThenInclude(a => a.Company)
            .Include(p => p.BankAccount)
            .AsQueryable();
        if (accountId.HasValue) q = q.Where(p => p.AccountId == accountId.Value);
        return await q.OrderByDescending(p => p.PaymentDate).ToListAsync(token);
    }

    public async Task<Payment?> GetPaymentAsync(Guid id, CancellationToken token) =>
        await db.Set<Payment>()
            .Include(p => p.Account).ThenInclude(a => a.Company)
            .Include(p => p.BankAccount)
            .FirstOrDefaultAsync(p => p.Id == id, token);

    public async Task AddPaymentAsync(Payment payment, CancellationToken token) =>
        await db.Set<Payment>().AddAsync(payment, token);

    public async Task<int> GetNextPaymentSeqAsync(DateTimeOffset date, CancellationToken token)
    {
        var dayStart = new DateTimeOffset(date.Date, TimeSpan.Zero);
        var dayEnd = dayStart.AddDays(1);
        var count = await db.Set<Payment>().CountAsync(p => p.CreatedAt >= dayStart && p.CreatedAt < dayEnd, token);
        return count + 1;
    }

    public async Task<IReadOnlyList<BankAccount>> ListBankAccountsAsync(CancellationToken token) =>
        await db.Set<BankAccount>().OrderBy(b => b.Code).ToListAsync(token);

    public async Task<BankAccount?> GetBankAccountAsync(Guid id, CancellationToken token) =>
        await db.Set<BankAccount>().FirstOrDefaultAsync(b => b.Id == id, token);

    public async Task AddBankAccountAsync(BankAccount account, CancellationToken token) =>
        await db.Set<BankAccount>().AddAsync(account, token);

    public async Task<bool> BankAccountCodeExistsAsync(string code, Guid? excludeId, CancellationToken token) =>
        await db.Set<BankAccount>().AnyAsync(b => b.Code == code && b.Id != (excludeId ?? Guid.Empty), token);

    public async Task<IReadOnlyList<BankTransaction>> ListBankTransactionsAsync(Guid bankAccountId, CancellationToken token) =>
        await db.Set<BankTransaction>()
            .Include(t => t.BankAccount)
            .Where(t => t.BankAccountId == bankAccountId)
            .OrderByDescending(t => t.TransactionDate)
            .ToListAsync(token);

    public async Task AddBankTransactionAsync(BankTransaction transaction, CancellationToken token) =>
        await db.Set<BankTransaction>().AddAsync(transaction, token);

    public async Task<CariAccount?> GetCariAccountAsync(Guid accountId, CancellationToken token) =>
        await db.Set<CariAccount>()
            .Include(a => a.Company)
            .FirstOrDefaultAsync(a => a.Id == accountId, token);

    public async Task<IReadOnlyList<CariTransaction>> ListCariTransactionsAsync(Guid accountId,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken token)
    {
        var q = db.Set<CariTransaction>().Where(t => t.AccountId == accountId);
        if (from.HasValue) q = q.Where(t => t.TransactionDate >= from.Value);
        if (to.HasValue) q = q.Where(t => t.TransactionDate <= to.Value);
        return await q.OrderBy(t => t.TransactionDate).ThenBy(t => t.CreatedAt).ToListAsync(token);
    }

    public async Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token) =>
        await db.Set<CariTransaction>().AddAsync(transaction, token);

    public async Task<IReadOnlyList<CariTransaction>> GetOverdueTransactionsAsync(CancellationToken token)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Set<CariTransaction>()
            .Where(t => t.DueDate.HasValue && t.DueDate < now)
            .OrderBy(t => t.DueDate)
            .ToListAsync(token);
    }

    public Task SaveAsync(CancellationToken token) => db.SaveChangesAsync(token);
}
