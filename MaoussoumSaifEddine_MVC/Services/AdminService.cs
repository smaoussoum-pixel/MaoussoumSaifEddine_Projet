using System.Security.Cryptography;
using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MaoussoumSaifEddine_MVC.Services;

public class AdminDashboardStats
{
    public int TotalClients { get; init; }
    public int ActiveBarbers { get; init; }
    public int TotalBarbers { get; init; }
    public int ActiveServices { get; init; }
    public int TodayAppointments { get; init; }
    public int PendingAppointments { get; init; }
    public int CompletedAppointments { get; init; }
    public decimal CompletedRevenue { get; init; }
    public int PendingReferrals { get; init; }
    public int RewardedReferrals { get; init; }
    public int EligibleRetentionClients { get; init; }
    public int TotalRetentionLogs { get; init; }
    public int TotalAiGenerations { get; init; }
}

public interface IAdminService
{
    Task<AdminDashboardStats> GetDashboardStatsAsync(CancellationToken ct = default);

    // Prestations (ServiceItem CRUD)
    Task<List<ServiceItem>> GetAllServicesAsync(CancellationToken ct = default);
    Task<ServiceItem?> GetServiceByIdAsync(int id, CancellationToken ct = default);
    Task<OperationResult> CreateServiceAsync(string name, string? description, decimal price, int durationMinutes, bool isActive, CancellationToken ct = default);
    Task<OperationResult> UpdateServiceAsync(int id, string name, string? description, decimal price, int durationMinutes, bool isActive, CancellationToken ct = default);
    Task<OperationResult> ToggleServiceStatusAsync(int id, CancellationToken ct = default);
    Task<OperationResult> DeleteServiceAsync(int id, CancellationToken ct = default);

    // Barbiers
    Task<List<Barber>> GetAllBarbersAsync(CancellationToken ct = default);
    Task<Barber?> GetBarberByIdAsync(int id, CancellationToken ct = default);
    Task<OperationResult> CreateBarberAsync(string fullName, string email, string? phoneNumber, string password, string specialty, bool isActive, CancellationToken ct = default);
    Task<OperationResult> UpdateBarberAsync(int id, string fullName, string specialty, bool isActive, CancellationToken ct = default);
    Task<OperationResult> ToggleBarberStatusAsync(int id, CancellationToken ct = default);
}

public class AdminService : IAdminService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IRetentionService _retentionService;

    public AdminService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IRetentionService retentionService)
    {
        _context = context;
        _userManager = userManager;
        _retentionService = retentionService;
    }

    public async Task<AdminDashboardStats> GetDashboardStatsAsync(CancellationToken ct = default)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        var clientRoleId = await _context.Roles
            .Where(r => r.Name == AppRoles.Client)
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);

        var totalClients = clientRoleId == null
            ? 0
            : await _context.UserRoles.CountAsync(ur => ur.RoleId == clientRoleId, ct);

        var totalBarbers = await _context.Barbers.CountAsync(ct);
        var activeBarbers = await _context.Barbers.CountAsync(b => b.IsActive, ct);
        var activeServices = await _context.ServiceItems.CountAsync(s => s.IsActive, ct);

        var todayAppointments = await _context.Appointments
            .CountAsync(a => a.StartAt >= today && a.StartAt < tomorrow && a.Status != AppointmentStatus.Annule, ct);
        var pendingAppointments = await _context.Appointments
            .CountAsync(a => a.Status == AppointmentStatus.EnAttente || a.Status == AppointmentStatus.EnCours, ct);
        var completedAppointments = await _context.Appointments
            .CountAsync(a => a.Status == AppointmentStatus.Termine, ct);

        var completedRevenue = await _context.AppointmentServices
            .Where(x => x.Appointment.Status == AppointmentStatus.Termine)
            .SumAsync(x => (decimal?)x.UnitPrice, ct) ?? 0m;

        var pendingReferrals = await _context.Referrals.CountAsync(r => r.Status == ReferralStatus.Pending, ct);
        var rewardedReferrals = await _context.Referrals.CountAsync(r => r.Status == ReferralStatus.Rewarded, ct);

        var eligibleRetention = await _retentionService.GetEligibleClientsAsync(ct);
        var totalRetentionLogs = await _context.RetentionLogs.CountAsync(ct);
        var totalAiGenerations = await _context.HairstyleGenerations.CountAsync(ct);

        return new AdminDashboardStats
        {
            TotalClients = totalClients,
            ActiveBarbers = activeBarbers,
            TotalBarbers = totalBarbers,
            ActiveServices = activeServices,
            TodayAppointments = todayAppointments,
            PendingAppointments = pendingAppointments,
            CompletedAppointments = completedAppointments,
            CompletedRevenue = completedRevenue,
            PendingReferrals = pendingReferrals,
            RewardedReferrals = rewardedReferrals,
            EligibleRetentionClients = eligibleRetention.Count,
            TotalRetentionLogs = totalRetentionLogs,
            TotalAiGenerations = totalAiGenerations
        };
    }

    // ---------------------------------------------------------------- Prestations

    public Task<List<ServiceItem>> GetAllServicesAsync(CancellationToken ct = default) =>
        _context.ServiceItems.AsNoTracking()
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

    public Task<ServiceItem?> GetServiceByIdAsync(int id, CancellationToken ct = default) =>
        _context.ServiceItems.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<OperationResult> CreateServiceAsync(string name, string? description, decimal price, int durationMinutes, bool isActive, CancellationToken ct = default)
    {
        var trimmedName = name.Trim();
        if (await _context.ServiceItems.AnyAsync(s => s.Name == trimmedName, ct))
        {
            return OperationResult.Failure("Une prestation portant ce nom existe déjà.");
        }

        _context.ServiceItems.Add(new ServiceItem
        {
            Name = trimmedName,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Price = price,
            DurationMinutes = durationMinutes,
            IsActive = isActive
        });

        await _context.SaveChangesAsync(ct);
        return OperationResult.Success($"Prestation « {trimmedName} » ajoutée.");
    }

    public async Task<OperationResult> UpdateServiceAsync(int id, string name, string? description, decimal price, int durationMinutes, bool isActive, CancellationToken ct = default)
    {
        var service = await _context.ServiceItems.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service == null)
        {
            return OperationResult.Failure("Prestation introuvable.");
        }

        var trimmedName = name.Trim();
        if (await _context.ServiceItems.AnyAsync(s => s.Name == trimmedName && s.Id != id, ct))
        {
            return OperationResult.Failure("Une autre prestation porte déjà ce nom.");
        }

        service.Name = trimmedName;
        service.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        service.Price = price;
        service.DurationMinutes = durationMinutes;
        service.IsActive = isActive;

        await _context.SaveChangesAsync(ct);
        return OperationResult.Success($"Prestation « {trimmedName} » mise à jour.");
    }

    public async Task<OperationResult> ToggleServiceStatusAsync(int id, CancellationToken ct = default)
    {
        var service = await _context.ServiceItems.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service == null)
        {
            return OperationResult.Failure("Prestation introuvable.");
        }

        service.IsActive = !service.IsActive;
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success(service.IsActive
            ? $"Prestation « {service.Name} » activée."
            : $"Prestation « {service.Name} » désactivée.");
    }

    public async Task<OperationResult> DeleteServiceAsync(int id, CancellationToken ct = default)
    {
        var service = await _context.ServiceItems.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (service == null)
        {
            return OperationResult.Failure("Prestation introuvable.");
        }

        var isReferenced = await _context.AppointmentServices.AnyAsync(x => x.ServiceItemId == id, ct);
        if (isReferenced)
        {
            return OperationResult.Failure("Impossible de supprimer cette prestation car elle est liée à des rendez-vous existants. Désactivez-la plutôt.");
        }

        _context.ServiceItems.Remove(service);
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success($"Prestation « {service.Name} » supprimée.");
    }

    // ---------------------------------------------------------------- Barbiers

    public Task<List<Barber>> GetAllBarbersAsync(CancellationToken ct = default) =>
        _context.Barbers.AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.Appointments)
            .OrderByDescending(b => b.IsActive)
            .ThenBy(b => b.FullName)
            .ToListAsync(ct);

    public Task<Barber?> GetBarberByIdAsync(int id, CancellationToken ct = default) =>
        _context.Barbers.AsNoTracking()
            .Include(b => b.User)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<OperationResult> CreateBarberAsync(string fullName, string email, string? phoneNumber, string password, string specialty, bool isActive, CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(normalizedEmail) != null)
        {
            return OperationResult.Failure("Un compte utilisateur existe déjà avec cette adresse email.");
        }

        var code = await GenerateUniqueReferralCodeAsync(ct);
        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            ReferralCode = code,
            MarketingOptIn = false,
            CreatedAt = DateTime.UtcNow
        };

        var createUserResult = await _userManager.CreateAsync(user, password);
        if (!createUserResult.Succeeded)
        {
            var errors = string.Join(" ", createUserResult.Errors.Select(e => e.Description));
            return OperationResult.Failure($"Création du compte barbier impossible : {errors}");
        }

        await _userManager.AddToRoleAsync(user, AppRoles.Barber);

        _context.Barbers.Add(new Barber
        {
            FullName = fullName.Trim(),
            Specialty = specialty.Trim(),
            IsActive = isActive,
            UserId = user.Id
        });

        await _context.SaveChangesAsync(ct);
        return OperationResult.Success($"Barbier « {fullName.Trim()} » créé avec son compte de connexion.");
    }

    public async Task<OperationResult> UpdateBarberAsync(int id, string fullName, string specialty, bool isActive, CancellationToken ct = default)
    {
        var barber = await _context.Barbers.Include(b => b.User).FirstOrDefaultAsync(b => b.Id == id, ct);
        if (barber == null)
        {
            return OperationResult.Failure("Barbier introuvable.");
        }

        barber.FullName = fullName.Trim();
        barber.Specialty = specialty.Trim();
        barber.IsActive = isActive;
        barber.User.FullName = barber.FullName;

        await _context.SaveChangesAsync(ct);
        return OperationResult.Success($"Profil barbier « {barber.FullName} » mis à jour.");
    }

    public async Task<OperationResult> ToggleBarberStatusAsync(int id, CancellationToken ct = default)
    {
        var barber = await _context.Barbers.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (barber == null)
        {
            return OperationResult.Failure("Barbier introuvable.");
        }

        barber.IsActive = !barber.IsActive;
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success(barber.IsActive
            ? $"Barbier « {barber.FullName} » activé."
            : $"Barbier « {barber.FullName} » désactivé.");
    }

    private async Task<string> GenerateUniqueReferralCodeAsync(CancellationToken ct)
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
            if (!await _context.Users.AnyAsync(u => u.ReferralCode == candidate, ct))
            {
                return candidate;
            }
        }

        return $"B{Guid.NewGuid():N}"[..12].ToUpperInvariant();
    }
}
