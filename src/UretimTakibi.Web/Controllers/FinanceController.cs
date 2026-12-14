using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.FinanceUsers), Route("finance")]
public sealed class FinanceController(FinanceService financeService, CompanyService companyService) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var payments = await financeService.ListPaymentsAsync(null, token);
        return View(payments);
    }

    [HttpGet("payment/{id:guid}")]
    public async Task<IActionResult> PaymentDetails(Guid id, CancellationToken token)
    {
        var detail = await financeService.GetPaymentAsync(id, token);
        if (detail is null) return NotFound();
        return View(detail);
    }

    [HttpGet("payment/new")]
    public async Task<IActionResult> CreatePayment(CancellationToken token)
    {
        await LoadPaymentLookups(token);
        return View(new PaymentFormModel());
    }

    [HttpPost("payment/new")]
    public async Task<IActionResult> CreatePayment(PaymentFormModel form, CancellationToken token)
    {
        try
        {
            var input = new SavePayment(form.AccountId, form.Direction, form.Method,
                form.Amount, form.PaymentDate, form.Description,
                form.BankAccountId, form.CheckNumber, form.CheckDueDate);
            var result = await financeService.CreatePaymentAsync(input, User.Identity?.Name ?? "system", token);
            TempData["Success"] = $"{result.PaymentNo} oluşturuldu.";
            return RedirectToAction(nameof(Index));
        }
        catch (ProductionRuleException ex)
        {
            ModelState.AddModelError("", ex.Message);
            await LoadPaymentLookups(token);
            return View(form);
        }
    }

    [HttpPost("payment/{id:guid}/check-status")]
    public async Task<IActionResult> UpdateCheckStatus(Guid id, CheckStatus status, CancellationToken token)
    {
        try
        {
            await financeService.UpdateCheckStatusAsync(id, status, token);
            TempData["Success"] = "Çek/senet durumu güncellendi.";
        }
        catch (ProductionRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(PaymentDetails), new { id });
    }

    [HttpGet("banks")]
    public async Task<IActionResult> BankAccounts(CancellationToken token)
    {
        var banks = await financeService.ListBankAccountsAsync(token);
        return View(banks);
    }

    [HttpGet("bank/new")]
    public async Task<IActionResult> CreateBankAccount() => View(new BankAccountFormModel());

    [HttpPost("bank/new")]
    public async Task<IActionResult> CreateBankAccount(BankAccountFormModel form, CancellationToken token)
    {
        try
        {
            var input = new SaveBankAccount(form.Code, form.BankName, form.BranchName,
                form.AccountNumber, form.Iban, form.Currency);
            await financeService.CreateBankAccountAsync(input, token);
            TempData["Success"] = "Banka hesabı oluşturuldu.";
            return RedirectToAction(nameof(BankAccounts));
        }
        catch (ProductionRuleException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View(form);
        }
    }

    [HttpGet("bank/{id:guid}/transactions")]
    public async Task<IActionResult> BankTransactions(Guid id, CancellationToken token)
    {
        var txs = await financeService.ListBankTransactionsAsync(id, token);
        ViewBag.BankAccountId = id;
        return View(txs);
    }

    [HttpGet("ekstre/{accountId:guid}")]
    public async Task<IActionResult> CariEkstre(Guid accountId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken token)
    {
        var ekstre = await financeService.GetCariExtreAsync(accountId, from, to, token);
        ViewBag.AccountId = accountId;
        return View(ekstre);
    }

    [HttpGet("overdue")]
    public async Task<IActionResult> Overdue(CancellationToken token)
    {
        var items = await financeService.GetOverdueItemsAsync(token);
        return View(items);
    }

    private async Task LoadPaymentLookups(CancellationToken token)
    {
        var companies = await companyService.ListAsync(typeFilter: null, token: token);
        ViewBag.Companies = companies;
        ViewBag.BankAccounts = await financeService.ListBankAccountsAsync(token);
    }
}

public sealed class PaymentFormModel
{
    public Guid AccountId { get; set; }
    public PaymentDirection Direction { get; set; } = PaymentDirection.Incoming;
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public decimal Amount { get; set; }
    public DateTimeOffset PaymentDate { get; set; } = DateTimeOffset.Now;
    public string? Description { get; set; }
    public Guid? BankAccountId { get; set; }
    public string? CheckNumber { get; set; }
    public DateTimeOffset? CheckDueDate { get; set; }
}

public sealed class BankAccountFormModel
{
    public string Code { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string? Iban { get; set; }
    public string? Currency { get; set; } = "TRY";
}
