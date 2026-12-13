using System.Security.Claims;
using Hotel.Data;
using Hotel.Data.Models;
using Hotel.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hotel.Web.Controllers;

public class AccountController : Controller
{
    private readonly HotelDbContext _db;
    private readonly ILogger<AccountController> _log;

    public AccountController(HotelDbContext db, ILogger<AccountController> log)
    {
        _db = db;
        _log = log;
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim();
        var existing = await _db.Clients.FirstOrDefaultAsync(c => c.Email == email);

        if (existing != null && existing.MotDePasseHash != null)
        {
            ModelState.AddModelError(nameof(vm.Email), "Un compte existe déjà avec cet email.");
            return View(vm);
        }

        // Si le client avait ete cree par la reception (sans mot de passe), on active son compte
        var client = existing ?? new Client { Email = email };
        client.Nom = vm.Nom.Trim();
        client.Prenom = vm.Prenom.Trim();
        client.Telephone = string.IsNullOrWhiteSpace(vm.Telephone) ? client.Telephone : vm.Telephone.Trim();
        client.CIN_Passeport = string.IsNullOrWhiteSpace(vm.CIN_Passeport) ? client.CIN_Passeport : vm.CIN_Passeport.Trim();
        client.MotDePasseHash = BCrypt.Net.BCrypt.HashPassword(vm.Password);
        if (existing == null) _db.Clients.Add(client);

        await _db.SaveChangesAsync();
        _log.LogInformation("Compte client cree : {Email}", client.Email);

        await SignInAsync(client, remember: false);
        TempData["Success"] = "Bienvenue ! Votre compte a été créé.";
        return RedirectToAction("Search", "Reservation");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim();
        var client = await _db.Clients.FirstOrDefaultAsync(c => c.Email == email);

        if (client?.MotDePasseHash == null || !BCrypt.Net.BCrypt.Verify(vm.Password, client.MotDePasseHash))
        {
            _log.LogWarning("Echec de connexion client pour {Email}", email);
            ModelState.AddModelError("", "Email ou mot de passe incorrect.");
            return View(vm);
        }

        await SignInAsync(client, vm.RememberMe);
        _log.LogInformation("Connexion client : {Email}", client.Email);

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return LocalRedirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task SignInAsync(Client c, bool remember)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, c.Id.ToString()),
            new(ClaimTypes.Name, $"{c.Prenom} {c.Nom}"),
            new(ClaimTypes.Email, c.Email),
            new(ClaimTypes.Role, "Client")
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = remember });
    }
}
