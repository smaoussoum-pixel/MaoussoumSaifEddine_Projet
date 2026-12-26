using System.Diagnostics;
using MaoussoumSaifEddine_MVC.Models;
using MaoussoumSaifEddine_MVC.Services;
using MaoussoumSaifEddine_MVC.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Controllers;

public class HomeController : Controller
{
    private readonly IBookingService _bookingService;
    private readonly SalonOptions _salon;
    private readonly LoyaltyOptions _loyalty;

    public HomeController(
        IBookingService bookingService,
        IOptions<SalonOptions> salon,
        IOptions<LoyaltyOptions> loyalty)
    {
        _bookingService = bookingService;
        _salon = salon.Value;
        _loyalty = loyalty.Value;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var services = await _bookingService.GetActiveServicesAsync(ct);
        var barbers = await _bookingService.GetActiveBarbersAsync(ct);

        var model = new HomeIndexViewModel
        {
            SalonName = _salon.Name,
            OpeningHour = _salon.OpeningHour,
            ClosingHour = _salon.ClosingHour,
            FreeBeardThreshold = _loyalty.FreeBeardThreshold,
            FreeCutThreshold = _loyalty.FreeCutThreshold,
            Services = services.Select(s => new ServiceSummaryViewModel
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                Price = s.Price,
                DurationMinutes = s.DurationMinutes,
                IsActive = s.IsActive
            }).ToList(),
            Barbers = barbers.Select(b => new BarberSummaryViewModel
            {
                Id = b.Id,
                FullName = b.FullName,
                Specialty = b.Specialty,
                IsActive = b.IsActive
            }).ToList()
        };

        return View(model);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
