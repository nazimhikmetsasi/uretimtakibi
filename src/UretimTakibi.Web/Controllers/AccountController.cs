using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UretimTakibi.Web.Models;

namespace UretimTakibi.Web.Controllers;

public sealed class AccountController(SignInManager<IdentityUser> signIn) : Controller
{
    [AllowAnonymous, HttpGet("/oturum")]
    public IActionResult Login(string? returnUrl) => View(new LoginForm { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost("/oturum")]
    public async Task<IActionResult> Login(LoginForm form)
    {
        if (!ModelState.IsValid) return View(form);
        var result = await signIn.PasswordSignInAsync(form.UserName.Trim(), form.Password, false, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(form.ReturnUrl) ? LocalRedirect(form.ReturnUrl!) : RedirectToAction("Index", "Orders");

        ModelState.AddModelError(string.Empty, "Oturum açılamadı. Kullanıcı adını ve parolayı kontrol et.");
        return View(form);
    }

    [Authorize, HttpGet("/oturum/yetki-yok")]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [Authorize, HttpPost("/oturum/kapat")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }
}
