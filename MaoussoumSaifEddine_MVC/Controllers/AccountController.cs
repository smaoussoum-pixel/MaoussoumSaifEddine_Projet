using System.Security.Cryptography;
using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaoussoumSaifEddine_MVC.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _context;
    private readonly IReferralService _referralService;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context,
        IReferralService referralService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _referralService = referralService;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? refCode = null, string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectByCurrentUserRole();
        }

        var model = new RegisterViewModel
        {
            ReferralCode = string.IsNullOrWhiteSpace(refCode) ? null : refCode.Trim().ToUpperInvariant(),
            ReturnUrl = returnUrl
        };

        return View(model);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(normalizedEmail) != null)
        {
            ModelState.AddModelError(nameof(model.Email), "Un compte existe déjà avec cette adresse email.");
            return View(model);
        }

        ApplicationUser? referrer = null;
        if (!string.IsNullOrWhiteSpace(model.ReferralCode))
        {
            referrer = await _referralService.FindReferrerByCodeAsync(model.ReferralCode);
            if (referrer == null)
            {
                ModelState.AddModelError(nameof(model.ReferralCode), "Ce code de parrainage est introuvable.");
                return View(model);
            }
        }

        var uniqueReferralCode = await GenerateUniqueReferralCodeAsync();

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = model.FullName.Trim(),
            PhoneNumber = model.PhoneNumber.Trim(),
            ReferralCode = uniqueReferralCode,
            MarketingOptIn = model.MarketingOptIn,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, AppRoles.Client);

        if (referrer != null)
        {
            var refResult = await _referralService.CreateReferralAsync(referrer.Id, user.Id);
            TempData["SuccessMessage"] = refResult.Succeeded
                ? $"Bienvenue {user.FullName} ! Compte créé et parrainage ({referrer.FullName}) enregistré."
                : $"Bienvenue {user.FullName} ! Compte créé. ({refResult.Message})";
        }
        else
        {
            TempData["SuccessMessage"] = $"Bienvenue {user.FullName} ! Votre compte client est prêt. Votre code parrainage : {user.ReferralCode}.";
        }

        await _signInManager.SignInAsync(user, isPersistent: false);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Dashboard", "Client");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectByCurrentUserRole();
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Email ou mot de passe incorrect.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user.UserName!,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Email ou mot de passe incorrect.");
            return View(model);
        }

        var roles = await _userManager.GetRolesAsync(user);
        var roleLabel = roles.FirstOrDefault() ?? AppRoles.Client;
        TempData["SuccessMessage"] = $"Connexion réussie ({user.FullName} — {roleLabel}).";

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        if (roles.Contains(AppRoles.Admin))
        {
            return RedirectToAction("Dashboard", "Admin");
        }
        if (roles.Contains(AppRoles.Barber))
        {
            return RedirectToAction("Schedule", "Barber");
        }

        return RedirectToAction("Dashboard", "Client");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        TempData["SuccessMessage"] = "Vous avez été déconnecté avec succès.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private IActionResult RedirectByCurrentUserRole()
    {
        if (User.IsInRole(AppRoles.Admin)) return RedirectToAction("Dashboard", "Admin");
        if (User.IsInRole(AppRoles.Barber)) return RedirectToAction("Schedule", "Barber");
        if (User.IsInRole(AppRoles.Client)) return RedirectToAction("Dashboard", "Client");
        return RedirectToAction("Index", "Home");
    }

    private async Task<string> GenerateUniqueReferralCodeAsync()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        for (int attempt = 0; attempt < 20; attempt++)
        {
            var suffix = new char[6];
            for (int i = 0; i < suffix.Length; i++)
            {
                suffix[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
            }

            var candidate = $"BARB{new string(suffix)}";
            if (!await _context.Users.AnyAsync(u => u.ReferralCode == candidate))
            {
                return candidate;
            }
        }

        return $"B{Guid.NewGuid():N}"[..12].ToUpperInvariant();
    }
}
