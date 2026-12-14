using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class CompanyMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<Company>(company =>
        {
            company.ToTable("Companies", "erp");
            company.Property(c => c.Code).HasMaxLength(CompanyService.MaxCodeLength);
            company.Property(c => c.Title).HasMaxLength(CompanyService.MaxTitleLength);
            company.Property(c => c.TaxOffice).HasMaxLength(100);
            company.Property(c => c.TaxNumber).HasMaxLength(20);
            company.Property(c => c.Address).HasMaxLength(500);
            company.Property(c => c.City).HasMaxLength(80);
            company.Property(c => c.District).HasMaxLength(CompanyService.MaxDistrictLength);
            company.Property(c => c.Phone).HasMaxLength(30);
            company.Property(c => c.Email).HasMaxLength(200);
            company.Property(c => c.Notes).HasMaxLength(500);
            company.HasIndex(c => c.Code).IsUnique();
        });
        model.Entity<CompanyContact>(contact =>
        {
            contact.ToTable("CompanyContacts", "erp");
            contact.Property(c => c.FullName).HasMaxLength(120);
            contact.Property(c => c.Title).HasMaxLength(80);
            contact.Property(c => c.Phone).HasMaxLength(30);
            contact.Property(c => c.Email).HasMaxLength(200);
            contact.HasOne<Company>().WithMany(c => c.Contacts)
                .HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<CariAccount>(account =>
        {
            account.ToTable("CariAccounts", "erp");
            account.Ignore(a => a.Balance);
            account.Property(a => a.DebitTotal).HasPrecision(18, 2);
            account.Property(a => a.CreditTotal).HasPrecision(18, 2);
            account.HasOne(a => a.Company).WithOne(c => c.Account)
                .HasForeignKey<CariAccount>(a => a.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<CariTransaction>(transaction =>
        {
            transaction.ToTable("CariTransactions", "erp");
            transaction.Property(t => t.Description).HasMaxLength(500);
            transaction.Property(t => t.Debit).HasPrecision(18, 2);
            transaction.Property(t => t.Credit).HasPrecision(18, 2);
            transaction.Property(t => t.ReferenceNumber).HasMaxLength(50);
            transaction.HasOne<CariAccount>().WithMany(a => a.Transactions)
                .HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
