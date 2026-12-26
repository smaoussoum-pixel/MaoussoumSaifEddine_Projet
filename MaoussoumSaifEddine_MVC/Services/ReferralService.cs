using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MaoussoumSaifEddine_MVC.Services;

public interface IReferralService
{
    Task<ApplicationUser?> FindReferrerByCodeAsync(string? referralCode, CancellationToken ct = default);

    /// <summary>Crée un parrainage Pending (bloque l'auto-parrainage, les doublons et les cycles).</summary>
    Task<OperationResult> CreateReferralAsync(string referrerId, string refereeId, CancellationToken ct = default);

    /// <summary>Récompense parrain + filleul après la 1re prestation validée (Termine) du filleul.</summary>
    Task<OperationResult> ProcessFirstValidatedAppointmentAsync(string refereeId, int appointmentId, CancellationToken ct = default);

    Task<OperationResult> RejectAsync(int referralId, CancellationToken ct = default);

    Task<List<Referral>> GetSentReferralsAsync(string referrerId, CancellationToken ct = default);
    Task<Referral?> GetReceivedReferralAsync(string refereeId, CancellationToken ct = default);
    Task<List<Referral>> GetAllAsync(CancellationToken ct = default);
}

public class ReferralService : IReferralService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<ReferralService> _logger;

    public ReferralService(ApplicationDbContext context, ILogger<ReferralService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ApplicationUser?> FindReferrerByCodeAsync(string? referralCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(referralCode))
        {
            return null;
        }

        var code = referralCode.Trim().ToUpperInvariant();
        return await _context.Users.FirstOrDefaultAsync(u => u.ReferralCode == code, ct);
    }

    public async Task<OperationResult> CreateReferralAsync(string referrerId, string refereeId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(referrerId) || string.IsNullOrWhiteSpace(refereeId))
        {
            return OperationResult.Failure("Parrain ou filleul invalide.");
        }

        if (referrerId == refereeId)
        {
            return OperationResult.Failure("L'auto-parrainage n'est pas autorisé.");
        }

        if (await _context.Referrals.AnyAsync(r => r.RefereeId == refereeId, ct))
        {
            return OperationResult.Failure("Ce client a déjà été parrainé.");
        }

        if (await _context.Referrals.AnyAsync(r => r.ReferrerId == refereeId && r.RefereeId == referrerId, ct))
        {
            return OperationResult.Failure("Parrainage croisé interdit : ce client est déjà votre parrain.");
        }

        var referee = await _context.Users.FirstOrDefaultAsync(u => u.Id == refereeId, ct);
        var referrerExists = await _context.Users.AnyAsync(u => u.Id == referrerId, ct);
        if (referee == null || !referrerExists)
        {
            return OperationResult.Failure("Parrain ou filleul introuvable.");
        }

        // Un client ayant déjà une prestation validée n'est plus un "nouveau" filleul.
        if (await _context.Appointments.AnyAsync(a => a.ClientId == refereeId && a.Status == AppointmentStatus.Termine, ct))
        {
            return OperationResult.Failure("Le parrainage est réservé aux nouveaux clients sans prestation validée.");
        }

        referee.ReferredByUserId = referrerId;
        _context.Referrals.Add(new Referral
        {
            ReferrerId = referrerId,
            RefereeId = refereeId,
            Status = ReferralStatus.Pending,
            CreatedAt = DateTime.UtcNow
        });

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Filet de sécurité : index unique RefereeId + contrainte CHECK anti auto-parrainage.
            _logger.LogWarning(ex, "Parrainage refusé par la base ({Referrer} -> {Referee})", referrerId, refereeId);
            return OperationResult.Failure("Ce parrainage n'est pas valide (doublon ou auto-parrainage).");
        }

        return OperationResult.Success("Parrainage enregistré : la récompense sera débloquée après la 1re prestation validée.");
    }

    public async Task<OperationResult> ProcessFirstValidatedAppointmentAsync(string refereeId, int appointmentId, CancellationToken ct = default)
    {
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        IDbContextTransaction? transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(ct)
            : null;

        try
        {
            var referral = await _context.Referrals
                .Include(r => r.Referrer)
                .Include(r => r.Referee)
                .FirstOrDefaultAsync(r => r.RefereeId == refereeId && r.Status == ReferralStatus.Pending, ct);

            if (referral == null)
            {
                return OperationResult.Success();
            }

            var hasValidatedAppointment = await _context.Appointments.AnyAsync(
                a => a.Id == appointmentId && a.ClientId == refereeId && a.Status == AppointmentStatus.Termine, ct);

            if (!hasValidatedAppointment)
            {
                return OperationResult.Failure("Le parrainage sera récompensé après la 1re prestation validée du filleul.");
            }

            var now = DateTime.UtcNow;
            referral.Status = ReferralStatus.Rewarded;
            referral.RewardedAt = now;

            _context.LoyaltyTransactions.AddRange(
                new LoyaltyTransaction
                {
                    ClientId = referral.ReferrerId,
                    AppointmentId = appointmentId,
                    Type = LoyaltyTransactionType.FreeBeardEarned,
                    CountDelta = 1,
                    Description = $"Parrainage récompensé : barbe offerte (filleul {referral.Referee.FullName})",
                    CreatedAt = now
                },
                new LoyaltyTransaction
                {
                    ClientId = referral.RefereeId,
                    AppointmentId = appointmentId,
                    Type = LoyaltyTransactionType.FreeBeardEarned,
                    CountDelta = 1,
                    Description = $"Bienvenue parrainage : barbe offerte (parrain {referral.Referrer.FullName})",
                    CreatedAt = now
                });

            await _context.SaveChangesAsync(ct);

            if (transaction != null)
            {
                await transaction.CommitAsync(ct);
            }

            _logger.LogInformation("Parrainage {ReferralId} récompensé ({Referrer} -> {Referee})",
                referral.Id, referral.ReferrerId, referral.RefereeId);

            return OperationResult.Success(
                $"🎁 Parrainage récompensé : barbe offerte pour {referral.Referrer.FullName} et {referral.Referee.FullName} !");
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(ct);
            }
            throw;
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public async Task<OperationResult> RejectAsync(int referralId, CancellationToken ct = default)
    {
        var referral = await _context.Referrals.FirstOrDefaultAsync(r => r.Id == referralId, ct);
        if (referral == null)
        {
            return OperationResult.Failure("Parrainage introuvable.");
        }

        if (referral.Status != ReferralStatus.Pending)
        {
            return OperationResult.Failure("Seul un parrainage en attente peut être rejeté.");
        }

        referral.Status = ReferralStatus.Rejected;
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success("Parrainage rejeté.");
    }

    public Task<List<Referral>> GetSentReferralsAsync(string referrerId, CancellationToken ct = default) =>
        _context.Referrals.AsNoTracking()
            .Include(r => r.Referee)
            .Where(r => r.ReferrerId == referrerId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

    public Task<Referral?> GetReceivedReferralAsync(string refereeId, CancellationToken ct = default) =>
        _context.Referrals.AsNoTracking()
            .Include(r => r.Referrer)
            .FirstOrDefaultAsync(r => r.RefereeId == refereeId, ct);

    public Task<List<Referral>> GetAllAsync(CancellationToken ct = default) =>
        _context.Referrals.AsNoTracking()
            .Include(r => r.Referrer)
            .Include(r => r.Referee)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);
}
