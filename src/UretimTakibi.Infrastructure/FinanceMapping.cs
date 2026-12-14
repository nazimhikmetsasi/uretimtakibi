using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public static class FinanceMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<Payment>(e =>
        {
            e.ToTable("Payments", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.PaymentNo).HasMaxLength(30);
            e.Property(x => x.Amount).HasPrecision(18, 4);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.CheckNumber).HasMaxLength(50);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
            e.HasOne(x => x.BankAccount).WithMany().HasForeignKey(x => x.BankAccountId);
        });

        model.Entity<BankAccount>(e =>
        {
            e.ToTable("BankAccounts", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(30);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.BankName).HasMaxLength(100);
            e.Property(x => x.BranchName).HasMaxLength(100);
            e.Property(x => x.AccountNumber).HasMaxLength(50);
            e.Property(x => x.Iban).HasMaxLength(34);
            e.Property(x => x.Currency).HasMaxLength(5);
            e.Property(x => x.Balance).HasPrecision(18, 4);
        });

        model.Entity<BankTransaction>(e =>
        {
            e.ToTable("BankTransactions", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 4);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.ReferenceNumber).HasMaxLength(50);
            e.HasOne(x => x.BankAccount).WithMany(b => b.Transactions).HasForeignKey(x => x.BankAccountId);
            e.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId);
        });
    }
}
