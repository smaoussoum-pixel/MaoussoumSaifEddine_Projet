using System.Security.Claims;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Controllers;

public class SalonController : Controller
{
    private readonly IQrCodeService _qrCodeService;
    private readonly IBookingService _bookingService;
    private readonly SalonOptions _salon;
    private readonly LoyaltyOptions _loyalty;

    public SalonController(
        IQrCodeService qrCodeService,
        IBookingService bookingService,
        IOptions<SalonOptions> salon,
        IOptions<LoyaltyOptions> loyalty)
    {
        _qrCodeService = qrCodeService;
        _bookingService = bookingService;
        _salon = salon.Value;
        _loyalty = loyalty.Value;
    }

    [HttpGet("/Salon/Qr")]
    [AllowAnonymous]
    public async Task<IActionResult> Qr(CancellationToken ct)
    {
        var requestBaseUrl = $"{Request.Scheme}://{Request.Host}";
        var walkInUrl = _qrCodeService.BuildAbsoluteUrl(requestBaseUrl, "/Salon/WalkIn");
        var registerUrl = _qrCodeService.BuildAbsoluteUrl(requestBaseUrl, "/Account/Register?returnUrl=%2FSalon%2FWalkIn");

        var savedPath = await _qrCodeService.SaveSalonQrAsync(walkInUrl, ct);

        var model = new SalonQrViewModel
        {
            SalonName = _salon.Name,
            WalkInUrl = walkInUrl,
            RegisterUrl = registerUrl,
            QrDataUri = _qrCodeService.GenerateDataUri(walkInUrl, 10),
            SavedQrImagePath = savedPath,
            OpeningHour = _salon.OpeningHour,
            ClosingHour = _salon.ClosingHour,
            FreeBeardThreshold = _loyalty.FreeBeardThreshold,
            FreeCutThreshold = _loyalty.FreeCutThreshold
        };

        return View(model);
    }

    [HttpGet("/Salon/QrImage")]
    [AllowAnonymous]
    public IActionResult QrImage()
    {
        var requestBaseUrl = $"{Request.Scheme}://{Request.Host}";
        var walkInUrl = _qrCodeService.BuildAbsoluteUrl(requestBaseUrl, "/Salon/WalkIn");
        var pngBytes = _qrCodeService.GeneratePng(walkInUrl, 12);
        return File(pngBytes, "image/png", "maoussoum-barber-qr.png");
    }

    [HttpGet("/Salon/WalkIn")]
    [Authorize(Roles = AppRoles.Client)]
    public async Task<IActionResult> WalkIn(CancellationToken ct)
    {
        var model = await BuildWalkInViewModelAsync(new WalkInBookingViewModel(), ct);
        return View(model);
    }

    [HttpPost("/Salon/WalkIn")]
    [Authorize(Roles = AppRoles.Client)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WalkIn(WalkInBookingViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await BuildWalkInViewModelAsync(model, ct);
            return View(model);
        }

        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _bookingService.CreateWalkInAsync(
            clientId,
            model.SelectedServiceIds,
            model.PreferredBarberId,
            model.Notes,
            ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await BuildWalkInViewModelAsync(model, ct);
            return View(model);
        }

        TempData["SuccessMessage"] = $"Réservation rapide QR enregistrée ! {result.Message}";
        return RedirectToAction("Appointments", "Client");
    }

    private async Task<WalkInBookingViewModel> BuildWalkInViewModelAsync(WalkInBookingViewModel model, CancellationToken ct)
    {
        var barbers = await _bookingService.GetActiveBarbersAsync(ct);
        var services = await _bookingService.GetActiveServicesAsync(ct);

        model.Barbers = barbers.Select(b => new BarberSummaryViewModel
        {
            Id = b.Id,
            FullName = b.FullName,
            Specialty = b.Specialty,
            IsActive = b.IsActive
        }).ToList();

        model.Services = services.Select(s => new ServiceSummaryViewModel
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            Price = s.Price,
            DurationMinutes = s.DurationMinutes,
            IsActive = s.IsActive
        }).ToList();

        return model;
    }
}
