using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web.Controllers;

[Authorize(Roles = ProductionRoles.CompanyUsers)]
[Route("firmalar")]
public sealed class CompaniesController(CompanyService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, CompanyType? tip, CancellationToken token)
    {
        ViewBag.Search = q;
        ViewBag.TypeFilter = tip;
        return View(await service.ListAsync(q, tip, token));
    }

    [HttpGet("yeni")]
    public IActionResult Create() => View("Edit", new CompanyFormModel());

    [HttpPost("yeni")]
    public async Task<IActionResult> Create(CompanyFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View("Edit", form);
        try
        {
            var id = await service.CreateAsync(form.ToSave(), token);
            TempData["Success"] = "Firma oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View("Edit", form);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken token)
    {
        var company = await service.GetAsync(id, token);
        return company is null ? NotFound() : View(company);
    }

    [HttpGet("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken token)
    {
        var company = await service.GetAsync(id, token);
        if (company is null) return NotFound();
        return View(CompanyFormModel.From(company));
    }

    [HttpPost("{id:guid}/duzenle")]
    public async Task<IActionResult> Edit(Guid id, CompanyFormModel form, CancellationToken token)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            await service.UpdateAsync(id, form.ToSave(), token);
            TempData["Success"] = "Firma güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (ProductionRuleException error)
        {
            ModelState.AddModelError("", error.Message);
            return View(form);
        }
    }

    [HttpPost("{id:guid}/durum")]
    public async Task<IActionResult> ToggleActive(Guid id, bool active, CancellationToken token)
    {
        try
        {
            await service.SetActiveAsync(id, active, token);
            TempData["Success"] = active ? "Firma aktif edildi." : "Firma pasif edildi.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/yetkili")]
    public async Task<IActionResult> AddContact(Guid id, ContactFormModel form, CancellationToken token)
    {
        try
        {
            await service.AddContactAsync(id, new SaveContact(form.FullName ?? "", form.Title, form.Phone, form.Email, form.IsPrimary), token);
            TempData["Success"] = "Yetkili eklendi.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("{id:guid}/yetkili/{contactId:guid}/sil")]
    public async Task<IActionResult> RemoveContact(Guid id, Guid contactId, CancellationToken token)
    {
        try
        {
            await service.RemoveContactAsync(id, contactId, token);
            TempData["Success"] = "Yetkili silindi.";
        }
        catch (ProductionRuleException error) { TempData["Error"] = error.Message; }
        return RedirectToAction(nameof(Details), new { id });
    }
}

public sealed class CompanyFormModel
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public CompanyType Type { get; set; } = CompanyType.Customer;
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }

    public SaveCompany ToSave() => new(Code, Title, Type, TaxOffice, TaxNumber, Address, City, Phone, Email, Notes)
    {
        District = District
    };

    public static CompanyFormModel From(CompanyDetail c) => new()
    {
        Code = c.Code,
        Title = c.Title,
        Type = c.Type,
        TaxOffice = c.TaxOffice,
        TaxNumber = c.TaxNumber,
        Address = c.Address,
        City = c.City,
        District = c.District,
        Phone = c.Phone,
        Email = c.Email,
        Notes = c.Notes
    };
}

public sealed class ContactFormModel
{
    public string? FullName { get; set; }
    public string? Title { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsPrimary { get; set; }
}
