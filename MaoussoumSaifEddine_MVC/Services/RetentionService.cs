using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Services;

public interface IRetentionService
{
    /// <summary>Clients MarketingOptIn inactifs depuis >= N jours, hors cooldown et sans RDV à venir.</summary>
    Task<List<RetentionCandidate>> GetEligibleClientsAsync(CancellationToken ct = default);

    /// <summary>Enregistre une notification personnalisée pour chaque client éligible.</summary>
    Task<RetentionRunResult> RunAsync(bool manual, CancellationToken ct = default);

    Task<List<RetentionLog>> GetRecentLogsAsync(int take = 100, CancellationToken ct = default);
}

public class RetentionService : IRetentionService
{
    private readonly ApplicationDbContext _context;
    private readonly ILoyaltyService _loyaltyService;
    private readonly RetentionOptions _options;
    private readonly SalonOptions _salon;
    private readonly ILogger<RetentionService> _logger;

    public RetentionService(
        ApplicationDbContext context,
        ILoyaltyService loyaltyService,
        IOptions<RetentionOptions> options,
        IOptions<SalonOptions> salon,
        ILogger<RetentionService> logger)
    {
        _context = context;
        _loyaltyService = loyaltyService;
        _options = options.Value;
        _salon = salon.Value;
        _logger = logger;
    }

    public async Task<List<RetentionCandidate>> GetEligibleClientsAsync(CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var nowLocal = DateTime.Now;
        var inactiveLimit = nowUtc.AddDays(-Math.Max(1, _options.InactivityDays));
        var cooldownLimit = nowUtc.AddDays(-Math.Max(1, _options.CooldownDays));

        var clientRoleId = await _context.Roles
            .Where(r => r.Name == AppRoles.Client)
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);

        if (clientRoleId == null)
        {
            return new List<RetentionCandidate>();
        }

        var rows = await (
            from u in _context.Users.AsNoTracking()
            join ur in _context.UserRoles on u.Id equals ur.UserId
            where ur.RoleId == clientRoleId
                  && u.MarketingOptIn
                  && ((u.LastVisitAt != null && u.LastVisitAt <= inactiveLimit)
                      || (u.LastVisitAt == null && u.CreatedAt <= inactiveLimit))
                  && !_context.RetentionLogs.Any(l => l.ClientId == u.Id && l.SentAt > cooldownLimit)
                  && !_context.Appointments.Any(a => a.ClientId == u.Id
                                                     && a.Status == AppointmentStatus.EnAttente
                                                     && a.StartAt > nowLocal)
            select new { u.Id, u.FullName, u.Email, u.LastVisitAt, u.CreatedAt }
        ).ToListAsync(ct);

        return rows
            .Select(r => new RetentionCandidate
            {
                ClientId = r.Id,
                FullName = r.FullName,
                Email = r.Email,
                LastVisitAt = r.LastVisitAt,
                DaysInactive = (int)Math.Floor((nowUtc - (r.LastVisitAt ?? r.CreatedAt)).TotalDays)
            })
            .OrderByDescending(c => c.DaysInactive)
            .ToList();
    }

    public async Task<RetentionRunResult> RunAsync(bool manual, CancellationToken ct = default)
    {
        var candidates = await GetEligibleClientsAsync(ct);
        var recipients = new List<string>();

        foreach (var candidate in candidates)
        {
            var loyalty = await _loyaltyService.GetSummaryAsync(candidate.ClientId, ct);

            _context.RetentionLogs.Add(new RetentionLog
            {
                ClientId = candidate.ClientId,
                SentAt = DateTime.UtcNow,
                Channel = RetentionChannel.Log,
                DaysInactive = candidate.DaysInactive,
                Message = BuildMessage(candidate, loyalty)
            });

            recipients.Add(candidate.FullName);
        }

        if (recipients.Count > 0)
        {
            await _context.SaveChangesAsync(ct);
        }

        _logger.LogInformation("Relance J+{Days} ({Mode}) : {Count} notification(s) enregistrée(s).",
            _options.InactivityDays, manual ? "manuelle" : "automatique", recipients.Count);

        return new RetentionRunResult
        {
            RunAt = DateTime.UtcNow,
            Manual = manual,
            CandidatesFound = candidates.Count,
            NotificationsSent = recipients.Count,
            Recipients = recipients
        };
    }

    public Task<List<RetentionLog>> GetRecentLogsAsync(int take = 100, CancellationToken ct = default) =>
        _context.RetentionLogs.AsNoTracking()
            .Include(l => l.Client)
            .OrderByDescending(l => l.SentAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

    private string BuildMessage(RetentionCandidate candidate, LoyaltySummary loyalty)
    {
        var firstName = candidate.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? candidate.FullName;

        string loyaltyHint;
        if (loyalty.AvailableFreeCuts > 0)
        {
            loyaltyHint = "Bonne nouvelle : une coupe offerte vous attend !";
        }
        else if (loyalty.AvailableFreeBeards > 0)
        {
            loyaltyHint = "Bonne nouvelle : une barbe offerte vous attend !";
        }
        else if (loyalty.CutsBeforeFreeBeard < loyalty.CutsBeforeFreeCut)
        {
            loyaltyHint = $"Plus que {loyalty.CutsBeforeFreeBeard} coupe(s) avant votre barbe offerte.";
        }
        else
        {
            loyaltyHint = $"Plus que {loyalty.CutsBeforeFreeCut} coupe(s) avant votre coupe offerte.";
        }

        return $"Bonjour {firstName}, cela fait {candidate.DaysInactive} jours que nous ne vous avons pas vu chez {_salon.Name}. " +
               $"{loyaltyHint} Réservez votre prochain créneau en ligne ou scannez le QR Code en salon.";
    }
}
