using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private readonly IAdminService _adminService;
    private readonly IBookingService _bookingService;
    private readonly IReferralService _referralService;
    private readonly IRetentionService _retentionService;
    private readonly RetentionOptions _retentionOptions;

    public AdminController(
        IAdminService adminService,
        IBookingService bookingService,
        IReferralService referralService,
        IRetentionService retentionService,
        IOptions<RetentionOptions> retentionOptions)
    {
        _adminService = adminService;
        _bookingService = bookingService;
        _referralService = referralService;
        _retentionService = retentionService;
        _retentionOptions = retentionOptions.Value;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var stats = await _adminService.GetDashboardStatsAsync(ct);
        var today = DateTime.Today;
        var todayAppts = await _bookingService.GetAppointmentsAsync(today, today.AddDays(1), ct);

        var model = new AdminDashboardViewModel
        {
            TotalClients = stats.TotalClients,
            ActiveBarbers = stats.ActiveBarbers,
            TotalBarbers = stats.TotalBarbers,
            ActiveServices = stats.ActiveServices,
            TodayAppointments = stats.TodayAppointments,
            PendingAppointments = stats.PendingAppointments,
            CompletedAppointments = stats.CompletedAppointments,
            CompletedRevenue = stats.CompletedRevenue,
            PendingReferrals = stats.PendingReferrals,
            RewardedReferrals = stats.RewardedReferrals,
            EligibleRetentionClients = stats.EligibleRetentionClients,
            TotalRetentionLogs = stats.TotalRetentionLogs,
            TotalAiGenerations = stats.TotalAiGenerations,
            TodaySchedule = todayAppts.Select(a => new AppointmentCardViewModel
            {
                Id = a.Id,
                ClientName = a.Client.FullName,
                ClientPhone = a.Client.PhoneNumber,
                BarberName = a.Barber.FullName,
                StartAt = a.StartAt,
                EndAt = a.EndAt,
                Type = a.Type,
                Status = a.Status,
                ValidatedByBarberAt = a.ValidatedByBarberAt,
                Notes = a.Notes,
                ServiceNames = a.AppointmentServices.Select(x => x.ServiceItem.Name).ToList(),
                TotalPrice = a.AppointmentServices.Sum(x => x.UnitPrice)
            }).ToList()
        };

        return View(model);
    }

    // ---------------------------------------------------------------- Prestations (CRUD)

    [HttpGet]
    public async Task<IActionResult> Services(CancellationToken ct)
    {
        var items = await _adminService.GetAllServicesAsync(ct);
        var model = new AdminServicesListViewModel
        {
            Services = items.Select(s => new ServiceSummaryViewModel
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                Price = s.Price,
                DurationMinutes = s.DurationMinutes,
                IsActive = s.IsActive
            }).ToList()
        };
        return View(model);
    }

    [HttpGet]
    public IActionResult CreateService() => View("ServiceForm", new ServiceFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateService(ServiceFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("ServiceForm", model);
        }

        var result = await _adminService.CreateServiceAsync(
            model.Name, model.Description, model.Price, model.DurationMinutes, model.IsActive, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("ServiceForm", model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Services));
    }

    [HttpGet]
    public async Task<IActionResult> EditService(int id, CancellationToken ct)
    {
        var service = await _adminService.GetServiceByIdAsync(id, ct);
        if (service == null)
        {
            TempData["ErrorMessage"] = "Prestation introuvable.";
            return RedirectToAction(nameof(Services));
        }

        var model = new ServiceFormViewModel
        {
            Id = service.Id,
            Name = service.Name,
            Description = service.Description,
            Price = service.Price,
            DurationMinutes = service.DurationMinutes,
            IsActive = service.IsActive
        };

        return View("ServiceForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditService(ServiceFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("ServiceForm", model);
        }

        var result = await _adminService.UpdateServiceAsync(
            model.Id, model.Name, model.Description, model.Price, model.DurationMinutes, model.IsActive, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("ServiceForm", model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Services));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleServiceStatus(int id, CancellationToken ct)
    {
        var result = await _adminService.ToggleServiceStatusAsync(id, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Services));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteService(int id, CancellationToken ct)
    {
        var result = await _adminService.DeleteServiceAsync(id, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Services));
    }

    // ---------------------------------------------------------------- Barbiers

    [HttpGet]
    public async Task<IActionResult> Barbers(CancellationToken ct)
    {
        var barbers = await _adminService.GetAllBarbersAsync(ct);
        var model = new AdminBarbersListViewModel
        {
            Barbers = barbers.Select(b => new AdminBarberItemViewModel
            {
                Id = b.Id,
                FullName = b.FullName,
                Specialty = b.Specialty,
                Email = b.User.Email ?? string.Empty,
                PhoneNumber = b.User.PhoneNumber,
                IsActive = b.IsActive,
                TotalAppointments = b.Appointments.Count
            }).ToList()
        };
        return View(model);
    }

    [HttpGet]
    public IActionResult CreateBarber() => View(new CreateBarberViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateBarber(CreateBarberViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _adminService.CreateBarberAsync(
            model.FullName, model.Email, model.PhoneNumber, model.Password, model.Specialty, model.IsActive, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Barbers));
    }

    [HttpGet]
    public async Task<IActionResult> EditBarber(int id, CancellationToken ct)
    {
        var barber = await _adminService.GetBarberByIdAsync(id, ct);
        if (barber == null)
        {
            TempData["ErrorMessage"] = "Barbier introuvable.";
            return RedirectToAction(nameof(Barbers));
        }

        var model = new EditBarberViewModel
        {
            Id = barber.Id,
            FullName = barber.FullName,
            Specialty = barber.Specialty,
            IsActive = barber.IsActive,
            Email = barber.User.Email ?? string.Empty
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditBarber(EditBarberViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _adminService.UpdateBarberAsync(model.Id, model.FullName, model.Specialty, model.IsActive, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Barbers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleBarberStatus(int id, CancellationToken ct)
    {
        var result = await _adminService.ToggleBarberStatusAsync(id, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Barbers));
    }

    // ---------------------------------------------------------------- Parrainages

    [HttpGet]
    public async Task<IActionResult> Referrals(CancellationToken ct)
    {
        var referrals = await _referralService.GetAllAsync(ct);
        var model = new AdminReferralsViewModel
        {
            Referrals = referrals.Select(r => new ReferralItemViewModel
            {
                Id = r.Id,
                ReferrerName = r.Referrer.FullName,
                RefereeName = r.Referee.FullName,
                RefereeEmail = r.Referee.Email ?? string.Empty,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                RewardedAt = r.RewardedAt
            }).ToList()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReferral(int id, CancellationToken ct)
    {
        var result = await _referralService.RejectAsync(id, ct);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Referrals));
    }

    // ---------------------------------------------------------------- Relance J+14

    [HttpGet]
    public async Task<IActionResult> Retention(CancellationToken ct)
    {
        var eligible = await _retentionService.GetEligibleClientsAsync(ct);
        var logs = await _retentionService.GetRecentLogsAsync(100, ct);

        var model = new AdminRetentionViewModel
        {
            InactivityDays = _retentionOptions.InactivityDays,
            CooldownDays = _retentionOptions.CooldownDays,
            EligibleClients = eligible,
            Logs = logs.Select(l => new RetentionLogItemViewModel
            {
                Id = l.Id,
                ClientName = l.Client.FullName,
                ClientEmail = l.Client.Email ?? string.Empty,
                SentAt = l.SentAt,
                Channel = l.Channel,
                DaysInactive = l.DaysInactive,
                Message = l.Message
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunRetention(CancellationToken ct)
    {
        var result = await _retentionService.RunAsync(manual: true, ct);
        TempData["SuccessMessage"] = result.NotificationsSent > 0
            ? $"Relance J+{_retentionOptions.InactivityDays} exécutée : {result.NotificationsSent} client(s) relancé(s) ({string.Join(", ", result.Recipients)})."
            : $"Relance J+{_retentionOptions.InactivityDays} exécutée : aucun nouveau client inactif éligible pour le moment.";

        return RedirectToAction(nameof(Retention));
    }
}
