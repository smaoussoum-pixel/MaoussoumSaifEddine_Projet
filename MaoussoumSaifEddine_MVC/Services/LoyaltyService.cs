using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Services;

public interface ILoyaltyService
{
    /// <summary>
    /// Enregistre la coupe validée d'un RDV au statut Termine et génère la récompense
    /// (5e coupe = barbe offerte, 10e coupe = coupe offerte). Idempotent.
    /// </summary>
    Task<LoyaltyProcessResult> RecordValidatedAppointmentAsync(int appointmentId, CancellationToken ct = default);

    Task<LoyaltySummary> GetSummaryAsync(string clientId, CancellationToken ct = default);

    Task<OperationResult> UseRewardAsync(string clientId, RewardKind kind, int? appointmentId, CancellationToken ct = default);
}

public class LoyaltyService : ILoyaltyService
{
    public const string UsedFreeBeardPrefix = "Récompense utilisée : Barbe offerte";
    public const string UsedFreeCutPrefix = "Récompense utilisée : Coupe offerte";

    private readonly ApplicationDbContext _context;
    private readonly LoyaltyOptions _options;
    private readonly ILogger<LoyaltyService> _logger;

    public LoyaltyService(ApplicationDbContext context, IOptions<LoyaltyOptions> options, ILogger<LoyaltyService> logger)
    {
        _context = context;
        _options = options.Value;
        _logger = logger;
    }

    private int BeardThreshold => Math.Max(1, _options.FreeBeardThreshold);
    private int CutThreshold => Math.Max(BeardThreshold + 1, _options.FreeCutThreshold);

    public async Task<LoyaltyProcessResult> RecordValidatedAppointmentAsync(int appointmentId, CancellationToken ct = default)
    {
        // Rejoint la transaction appelante (ex. validation barbier) ou ouvre la sienne.
        var ownsTransaction = _context.Database.CurrentTransaction == null;
        IDbContextTransaction? transaction = ownsTransaction
            ? await _context.Database.BeginTransactionAsync(ct)
            : null;

        try
        {
            var appointment = await _context.Appointments
                .Include(a => a.Barber)
                .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

            if (appointment == null || appointment.Status != AppointmentStatus.Termine)
            {
                return new LoyaltyProcessResult
                {
                    Processed = false,
                    Message = "La fidélité n'est calculée que pour une prestation au statut Terminé."
                };
            }

            var alreadyCounted = await _context.LoyaltyTransactions.AnyAsync(
                t => t.AppointmentId == appointmentId && t.Type == LoyaltyTransactionType.CutValidated, ct);

            var previousCuts = await _context.LoyaltyTransactions
                .Where(t => t.ClientId == appointment.ClientId && t.Type == LoyaltyTransactionType.CutValidated)
                .SumAsync(t => t.CountDelta, ct);

            if (alreadyCounted)
            {
                return new LoyaltyProcessResult
                {
                    Processed = false,
                    TotalValidatedCuts = previousCuts,
                    Message = "Cette prestation a déjà été comptabilisée."
                };
            }

            var total = previousCuts + 1;
            var now = DateTime.UtcNow;

            _context.LoyaltyTransactions.Add(new LoyaltyTransaction
            {
                ClientId = appointment.ClientId,
                AppointmentId = appointment.Id,
                Type = LoyaltyTransactionType.CutValidated,
                CountDelta = 1,
                Description = $"Coupe validée par {appointment.Barber.FullName} (total : {total})",
                CreatedAt = now
            });

            LoyaltyTransactionType? reward = null;
            string message;

            if (total % CutThreshold == 0)
            {
                reward = LoyaltyTransactionType.FreeCutEarned;
                message = $"🎉 {total}e coupe validée : une COUPE OFFERTE a été générée !";
            }
            else if (total % BeardThreshold == 0)
            {
                reward = LoyaltyTransactionType.FreeBeardEarned;
                message = $"🎉 {total}e coupe validée : une BARBE OFFERTE a été générée !";
            }
            else
            {
                message = $"Coupe validée ({total} au total).";
            }

            if (reward.HasValue)
            {
                _context.LoyaltyTransactions.Add(new LoyaltyTransaction
                {
                    ClientId = appointment.ClientId,
                    AppointmentId = appointment.Id,
                    Type = reward.Value,
                    CountDelta = 1,
                    Description = reward == LoyaltyTransactionType.FreeCutEarned
                        ? $"Coupe offerte gagnée ({total}e coupe validée)"
                        : $"Barbe offerte gagnée ({total}e coupe validée)",
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync(ct);

            if (transaction != null)
            {
                await transaction.CommitAsync(ct);
            }

            _logger.LogInformation("Fidélité : client {ClientId} -> {Total} coupes, récompense {Reward}",
                appointment.ClientId, total, reward?.ToString() ?? "aucune");

            return new LoyaltyProcessResult
            {
                Processed = true,
                TotalValidatedCuts = total,
                RewardEarned = reward,
                Message = message
            };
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

    public async Task<LoyaltySummary> GetSummaryAsync(string clientId, CancellationToken ct = default)
    {
        var transactions = await _context.LoyaltyTransactions
            .AsNoTracking()
            .Where(t => t.ClientId == clientId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        var totalCuts = transactions.Where(t => t.Type == LoyaltyTransactionType.CutValidated).Sum(t => t.CountDelta);
        var beardsEarned = transactions.Count(t => t.Type == LoyaltyTransactionType.FreeBeardEarned);
        var cutsEarned = transactions.Count(t => t.Type == LoyaltyTransactionType.FreeCutEarned);
        var beardsUsed = transactions.Count(t => t.Type == LoyaltyTransactionType.RewardUsed && t.Description.StartsWith(UsedFreeBeardPrefix));
        var cutsUsed = transactions.Count(t => t.Type == LoyaltyTransactionType.RewardUsed && t.Description.StartsWith(UsedFreeCutPrefix));

        return new LoyaltySummary
        {
            TotalValidatedCuts = totalCuts,
            FreeBeardThreshold = BeardThreshold,
            FreeCutThreshold = CutThreshold,
            CyclePosition = totalCuts % CutThreshold,
            CutsBeforeFreeBeard = CutsUntil(totalCuts, n => n % BeardThreshold == 0 && n % CutThreshold != 0),
            CutsBeforeFreeCut = CutsUntil(totalCuts, n => n % CutThreshold == 0),
            AvailableFreeBeards = Math.Max(0, beardsEarned - beardsUsed),
            AvailableFreeCuts = Math.Max(0, cutsEarned - cutsUsed),
            RecentTransactions = transactions.Take(20).ToList()
        };
    }

    public async Task<OperationResult> UseRewardAsync(string clientId, RewardKind kind, int? appointmentId, CancellationToken ct = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        var summary = await GetSummaryAsync(clientId, ct);
        var available = kind == RewardKind.FreeBeard ? summary.AvailableFreeBeards : summary.AvailableFreeCuts;
        if (available <= 0)
        {
            return OperationResult.Failure("Aucune récompense de ce type n'est disponible pour ce client.");
        }

        if (appointmentId.HasValue &&
            !await _context.Appointments.AnyAsync(a => a.Id == appointmentId && a.ClientId == clientId, ct))
        {
            return OperationResult.Failure("Le rendez-vous indiqué n'appartient pas à ce client.");
        }

        _context.LoyaltyTransactions.Add(new LoyaltyTransaction
        {
            ClientId = clientId,
            AppointmentId = appointmentId,
            Type = LoyaltyTransactionType.RewardUsed,
            CountDelta = -1,
            Description = kind == RewardKind.FreeBeard ? UsedFreeBeardPrefix : UsedFreeCutPrefix,
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return OperationResult.Success(kind == RewardKind.FreeBeard
            ? "Barbe offerte utilisée avec succès."
            : "Coupe offerte utilisée avec succès.");
    }

    private int CutsUntil(int currentTotal, Func<int, bool> isRewardStep)
    {
        for (var n = currentTotal + 1; n <= currentTotal + CutThreshold * 2; n++)
        {
            if (isRewardStep(n))
            {
                return n - currentTotal;
            }
        }
        return CutThreshold;
    }
}
