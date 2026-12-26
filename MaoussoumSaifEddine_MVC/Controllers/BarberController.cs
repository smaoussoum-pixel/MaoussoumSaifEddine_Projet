using System.Security.Claims;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaoussoumSaifEddine_MVC.Controllers;

[Authorize(Roles = AppRoles.Barber + "," + AppRoles.Admin)]
public class BarberController : Controller
{
    private readonly IBookingService _bookingService;

    public BarberController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(DateTime? date = null, int? barberId = null, CancellationToken ct = default)
    {
        var selectedDate = (date ?? DateTime.Today).Date;
        var isAdmin = User.IsInRole(AppRoles.Admin);
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var activeBarbers = await _bookingService.GetActiveBarbersAsync(ct);
        List<Appointment> appointments;
        string barberName;
        int? effectiveBarberId = null;

        if (isAdmin)
        {
            if (barberId.HasValue && activeBarbers.Any(b => b.Id == barberId.Value))
            {
                effectiveBarberId = barberId.Value;
                barberName = activeBarbers.First(b => b.Id == barberId.Value).FullName;
                appointments = await _bookingService.GetBarberAppointmentsAsync(barberId.Value, selectedDate, ct);
            }
            else
            {
                barberName = "Tous les barbiers";
                appointments = await _bookingService.GetAppointmentsAsync(selectedDate, selectedDate.AddDays(1), ct);
            }
        }
        else
        {
            var barber = await _bookingService.GetBarberByUserIdAsync(currentUserId, ct);
            if (barber == null)
            {
                TempData["ErrorMessage"] = "Aucun profil barbier n'est associé à votre compte.";
                return RedirectToAction("Index", "Home");
            }

            effectiveBarberId = barber.Id;
            barberName = barber.FullName;
            appointments = await _bookingService.GetBarberAppointmentsAsync(barber.Id, selectedDate, ct);
        }

        var cards = appointments.Select(a => new AppointmentCardViewModel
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
        }).ToList();

        var model = new BarberScheduleViewModel
        {
            SelectedDate = selectedDate,
            SelectedBarberId = effectiveBarberId,
            BarberName = barberName,
            IsAdminView = isAdmin,
            EnAttenteCount = cards.Count(c => c.Status == AppointmentStatus.EnAttente),
            EnCoursCount = cards.Count(c => c.Status == AppointmentStatus.EnCours),
            TermineCount = cards.Count(c => c.Status == AppointmentStatus.Termine),
            AnnuleCount = cards.Count(c => c.Status == AppointmentStatus.Annule),
            AllBarbers = activeBarbers.Select(b => new BarberSummaryViewModel
            {
                Id = b.Id,
                FullName = b.FullName,
                Specialty = b.Specialty,
                IsActive = b.IsActive
            }).ToList(),
            Appointments = cards
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id, DateTime? date, int? barberId, CancellationToken ct)
    {
        var result = await _bookingService.StartAsync(
            id,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            User.IsInRole(AppRoles.Admin),
            ct);

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Schedule), new { date = date?.ToString("yyyy-MM-dd"), barberId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, DateTime? date, int? barberId, CancellationToken ct)
    {
        var result = await _bookingService.CompleteAsync(
            id,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            User.IsInRole(AppRoles.Admin),
            ct);

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Schedule), new { date = date?.ToString("yyyy-MM-dd"), barberId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, DateTime? date, int? barberId, CancellationToken ct)
    {
        var result = await _bookingService.CancelAsync(
            id,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            User.IsInRole(AppRoles.Admin),
            ct);

        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Schedule), new { date = date?.ToString("yyyy-MM-dd"), barberId });
    }
}
