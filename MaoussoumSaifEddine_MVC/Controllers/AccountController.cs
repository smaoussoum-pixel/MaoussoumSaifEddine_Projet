using System.Security.Cryptography;
using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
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

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? refCode = null, string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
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
            var code = model.ReferralCode.Trim().ToUpperInvariant();
            referrer = await _context.Users.FirstOrDefaultAsync(u => u.ReferralCode == code);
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
            ReferredByUserId = referrer?.Id,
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

        // Enregistrement du parrainage en statut Pending (récompensé après la 1re prestation validée)
        if (referrer != null && referrer.Id != user.Id)
        {
            var alreadyExists = await _context.Referrals.AnyAsync(r => r.RefereeId == user.Id);
            if (!alreadyExists)
            {
                _context.Referrals.Add(new Referral
                {
                    ReferrerId = referrer.Id,
                    RefereeId = user.Id,
                    Status = ReferralStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }
        }

        await _signInManager.SignInAsync(user, isPersistent: false);

        TempData["SuccessMessage"] = referrer != null
            ? $"Bienvenue {user.FullName} ! Votre compte client est créé et votre parrainage ({referrer.FullName}) est enregistré."
            : $"Bienvenue {user.FullName} ! Votre compte client est prêt. Votre code parrainage : {user.ReferralCode}.";

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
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

        return RedirectToAction("Index", "Home");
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
