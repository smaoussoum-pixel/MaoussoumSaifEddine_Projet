using System.Globalization;
using System.Security.Claims;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Controllers;

[Authorize(Roles = AppRoles.Client)]
public class ClientController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBookingService _bookingService;
    private readonly ILoyaltyService _loyaltyService;
    private readonly IReferralService _referralService;
    private readonly IHairstyleAiService _hairstyleAiService;
    private readonly IQrCodeService _qrCodeService;
    private readonly SalonOptions _salon;

    public ClientController(
        UserManager<ApplicationUser> userManager,
        IBookingService bookingService,
        ILoyaltyService loyaltyService,
        IReferralService referralService,
        IHairstyleAiService hairstyleAiService,
        IQrCodeService qrCodeService,
        IOptions<SalonOptions> salon)
    {
        _userManager = userManager;
        _bookingService = bookingService;
        _loyaltyService = loyaltyService;
        _referralService = referralService;
        _hairstyleAiService = hairstyleAiService;
        _qrCodeService = qrCodeService;
        _salon = salon.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login", "Account");
        }

        var loyalty = await _loyaltyService.GetSummaryAsync(user.Id, ct);
        var appointments = await _bookingService.GetClientAppointmentsAsync(user.Id, ct);
        var sentReferrals = await _referralService.GetSentReferralsAsync(user.Id, ct);
        var receivedReferral = await _referralService.GetReceivedReferralAsync(user.Id, ct);

        var requestBaseUrl = $"{Request.Scheme}://{Request.Host}";
        var shareUrl = _qrCodeService.BuildAbsoluteUrl(
            requestBaseUrl,
            $"/Account/Register?refCode={Uri.EscapeDataString(user.ReferralCode)}");

        var model = new ClientDashboardViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            ReferralCode = user.ReferralCode,
            ReferralShareUrl = shareUrl,
            LastVisitAt = user.LastVisitAt,
            TotalValidatedCuts = loyalty.TotalValidatedCuts,
            FreeBeardThreshold = loyalty.FreeBeardThreshold,
            FreeCutThreshold = loyalty.FreeCutThreshold,
            CyclePosition = loyalty.CyclePosition,
            CutsBeforeFreeBeard = loyalty.CutsBeforeFreeBeard,
            CutsBeforeFreeCut = loyalty.CutsBeforeFreeCut,
            AvailableFreeBeards = loyalty.AvailableFreeBeards,
            AvailableFreeCuts = loyalty.AvailableFreeCuts,
            RecentTransactions = loyalty.RecentTransactions.Select(t => new LoyaltyTransactionItemViewModel
            {
                CreatedAt = t.CreatedAt,
                Type = t.Type,
                CountDelta = t.CountDelta,
                Description = t.Description
            }).ToList(),
            UpcomingAppointments = appointments
                .Where(a => a.Status is AppointmentStatus.EnAttente or AppointmentStatus.EnCours)
                .OrderBy(a => a.StartAt)
                .Take(5)
                .Select(MapAppointment)
                .ToList(),
            SentReferrals = sentReferrals.Select(r => new ReferralItemViewModel
            {
                Id = r.Id,
                ReferrerName = user.FullName,
                RefereeName = r.Referee.FullName,
                RefereeEmail = r.Referee.Email ?? string.Empty,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                RewardedAt = r.RewardedAt
            }).ToList(),
            ReferredByName = receivedReferral?.Referrer.FullName,
            ReceivedReferralStatus = receivedReferral?.Status
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Book(int? barberId = null, DateTime? date = null, CancellationToken ct = default)
    {
        var model = new BookAppointmentViewModel
        {
            Date = (date ?? DateTime.Today.AddDays(1)).Date
        };

        await PopulateBookingOptionsAsync(model, barberId, ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(BookAppointmentViewModel model, CancellationToken ct)
    {
        if (!TimeSpan.TryParseExact(model.Time, @"hh\:mm", CultureInfo.InvariantCulture, out var parsedTime))
        {
            ModelState.AddModelError(nameof(model.Time), "Format d'heure invalide (ex. 10:30).");
        }

        if (!ModelState.IsValid)
        {
            await PopulateBookingOptionsAsync(model, model.BarberId, ct);
            return View(model);
        }

        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var startAt = model.Date.Date.Add(parsedTime);

        var result = await _bookingService.CreateScheduledAsync(
            clientId,
            model.BarberId,
            startAt,
            model.SelectedServiceIds,
            model.Notes,
            ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateBookingOptionsAsync(model, model.BarberId, ct);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Appointments));
    }

    [HttpGet]
    public async Task<IActionResult> Appointments(CancellationToken ct)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var appointments = await _bookingService.GetClientAppointmentsAsync(clientId, ct);

        var model = new ClientAppointmentsViewModel
        {
            Appointments = appointments.Select(MapAppointment).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelAppointment(int id, CancellationToken ct)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _bookingService.CancelAsync(id, clientId, isAdmin: false, ct);

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Appointments));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UseReward(RewardKind kind, CancellationToken ct)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _loyaltyService.UseRewardAsync(clientId, kind, appointmentId: null, ct);

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Dashboard));
    }

    [HttpGet]
    public async Task<IActionResult> HairstyleAi(CancellationToken ct)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var model = await BuildHairstyleAiViewModelAsync(clientId, new HairstyleAiViewModel(), null, ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HairstyleAi(HairstyleAiViewModel model, CancellationToken ct)
    {
        var clientId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        if (!ModelState.IsValid)
        {
            await BuildHairstyleAiViewModelAsync(clientId, model, null, ct);
            return View(model);
        }

        var result = await _hairstyleAiService.GenerateAsync(
            clientId,
            model.Portrait,
            model.FaceShape,
            model.RequestedStyle,
            ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await BuildHairstyleAiViewModelAsync(clientId, model, null, ct);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        var freshModel = await BuildHairstyleAiViewModelAsync(clientId, new HairstyleAiViewModel(), result.Data, ct);
        return View(freshModel);
    }

    // ---------------------------------------------------------------- Helpers

    private async Task PopulateBookingOptionsAsync(BookAppointmentViewModel model, int? selectedBarberId, CancellationToken ct)
    {
        var barbers = await _bookingService.GetActiveBarbersAsync(ct);
        var services = await _bookingService.GetActiveServicesAsync(ct);

        model.OpeningHour = _salon.OpeningHour;
        model.ClosingHour = _salon.ClosingHour;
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

        if (selectedBarberId.HasValue && model.Barbers.Any(b => b.Id == selectedBarberId.Value))
        {
            model.BarberId = selectedBarberId.Value;
        }
        else if (model.BarberId == 0 && model.Barbers.Count > 0)
        {
            model.BarberId = model.Barbers[0].Id;
        }

        if (model.BarberId > 0)
        {
            model.SuggestedSlots = await _bookingService.GetAvailableSlotsAsync(model.BarberId, model.Date, 30, ct);
        }
    }

    private async Task<HairstyleAiViewModel> BuildHairstyleAiViewModelAsync(
        string clientId,
        HairstyleAiViewModel model,
        HairstyleGeneration? latest,
        CancellationToken ct)
    {
        var history = await _hairstyleAiService.GetHistoryAsync(clientId, 10, ct);
        model.AvailableFaceShapes = new List<string> { HairstyleAiService.AutoFaceShape };
        model.AvailableFaceShapes.AddRange(_hairstyleAiService.SupportedFaceShapes);

        model.History = history.Select(MapGeneration).ToList();
        model.LatestGeneration = latest != null ? MapGeneration(latest) : model.History.FirstOrDefault();

        return model;
    }

    private HairstyleHistoryItemViewModel MapGeneration(HairstyleGeneration g) => new()
    {
        Id = g.Id,
        SourceImagePath = g.SourceImagePath,
        FaceShape = g.FaceShape,
        RequestedStyle = g.RequestedStyle,
        ProviderUsed = g.ProviderUsed,
        CreatedAt = g.CreatedAt,
        Suggestions = _hairstyleAiService.ParseSuggestions(g.GeneratedSuggestionsJson).ToList()
    };

    private static AppointmentCardViewModel MapAppointment(Appointment a) => new()
    {
        Id = a.Id,
        ClientName = a.Client?.FullName ?? string.Empty,
        ClientPhone = a.Client?.PhoneNumber,
        BarberName = a.Barber?.FullName ?? string.Empty,
        StartAt = a.StartAt,
        EndAt = a.EndAt,
        Type = a.Type,
        Status = a.Status,
        ValidatedByBarberAt = a.ValidatedByBarberAt,
        Notes = a.Notes,
        ServiceNames = a.AppointmentServices.Select(x => x.ServiceItem.Name).ToList(),
        TotalPrice = a.AppointmentServices.Sum(x => x.UnitPrice)
    };
}
