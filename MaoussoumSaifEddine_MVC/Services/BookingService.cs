using System.Data;
using MaoussoumSaifEddine_MVC.Data;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MaoussoumSaifEddine_MVC.Services;

public interface IBookingService
{
    Task<List<Barber>> GetActiveBarbersAsync(CancellationToken ct = default);
    Task<List<ServiceItem>> GetActiveServicesAsync(CancellationToken ct = default);
    Task<Barber?> GetBarberByUserIdAsync(string userId, CancellationToken ct = default);

    /// <summary>Vrai si le barbier n'a aucun RDV non annulé chevauchant [startAt, endAt[.</summary>
    Task<bool> IsSlotAvailableAsync(int barberId, DateTime startAt, DateTime endAt, int? excludeAppointmentId = null, CancellationToken ct = default);

    Task<List<DateTime>> GetAvailableSlotsAsync(int barberId, DateTime day, int durationMinutes, CancellationToken ct = default);

    Task<OperationResult<int>> CreateScheduledAsync(string clientId, int barberId, DateTime startAt, IReadOnlyCollection<int> serviceIds, string? notes, CancellationToken ct = default);

    /// <summary>Réservation rapide en salon (QR Code) : premier créneau libre aujourd'hui.</summary>
    Task<OperationResult<int>> CreateWalkInAsync(string clientId, IReadOnlyCollection<int> serviceIds, int? preferredBarberId, string? notes, CancellationToken ct = default);

    Task<OperationResult> StartAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default);

    /// <summary>Validation barbier : statut Termine + fidélité + parrainage (transaction unique).</summary>
    Task<OperationResult> CompleteAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default);

    Task<OperationResult> CancelAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default);

    Task<Appointment?> GetByIdAsync(int appointmentId, CancellationToken ct = default);
    Task<List<Appointment>> GetClientAppointmentsAsync(string clientId, CancellationToken ct = default);
    Task<List<Appointment>> GetBarberAppointmentsAsync(int barberId, DateTime day, CancellationToken ct = default);
    Task<List<Appointment>> GetAppointmentsAsync(DateTime from, DateTime to, CancellationToken ct = default);
}

public class BookingService : IBookingService
{
    private readonly ApplicationDbContext _context;
    private readonly ILoyaltyService _loyaltyService;
    private readonly IReferralService _referralService;
    private readonly SalonOptions _salon;
    private readonly ILogger<BookingService> _logger;

    public BookingService(
        ApplicationDbContext context,
        ILoyaltyService loyaltyService,
        IReferralService referralService,
        IOptions<SalonOptions> salonOptions,
        ILogger<BookingService> logger)
    {
        _context = context;
        _loyaltyService = loyaltyService;
        _referralService = referralService;
        _salon = salonOptions.Value;
        _logger = logger;
    }

    // ---------------------------------------------------------------- Lecture

    public Task<List<Barber>> GetActiveBarbersAsync(CancellationToken ct = default) =>
        _context.Barbers.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.FullName).ToListAsync(ct);

    public Task<List<ServiceItem>> GetActiveServicesAsync(CancellationToken ct = default) =>
        _context.ServiceItems.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Price).ToListAsync(ct);

    public Task<Barber?> GetBarberByUserIdAsync(string userId, CancellationToken ct = default) =>
        _context.Barbers.AsNoTracking().FirstOrDefaultAsync(b => b.UserId == userId, ct);

    public Task<Appointment?> GetByIdAsync(int appointmentId, CancellationToken ct = default) =>
        WithDetails(_context.Appointments.AsNoTracking()).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

    public Task<List<Appointment>> GetClientAppointmentsAsync(string clientId, CancellationToken ct = default) =>
        WithDetails(_context.Appointments.AsNoTracking())
            .Where(a => a.ClientId == clientId)
            .OrderByDescending(a => a.StartAt)
            .ToListAsync(ct);

    public Task<List<Appointment>> GetBarberAppointmentsAsync(int barberId, DateTime day, CancellationToken ct = default)
    {
        var start = day.Date;
        var end = start.AddDays(1);
        return WithDetails(_context.Appointments.AsNoTracking())
            .Where(a => a.BarberId == barberId && a.StartAt >= start && a.StartAt < end)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);
    }

    public Task<List<Appointment>> GetAppointmentsAsync(DateTime from, DateTime to, CancellationToken ct = default) =>
        WithDetails(_context.Appointments.AsNoTracking())
            .Where(a => a.StartAt >= from && a.StartAt < to)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);

    // ---------------------------------------------------------------- Anti-conflit

    public async Task<bool> IsSlotAvailableAsync(int barberId, DateTime startAt, DateTime endAt, int? excludeAppointmentId = null, CancellationToken ct = default) =>
        !await OverlappingQuery(barberId, startAt, endAt, excludeAppointmentId).AnyAsync(ct);

    public async Task<List<DateTime>> GetAvailableSlotsAsync(int barberId, DateTime day, int durationMinutes, CancellationToken ct = default)
    {
        var slots = new List<DateTime>();
        if (durationMinutes <= 0)
        {
            return slots;
        }

        var opening = day.Date.AddHours(_salon.OpeningHour);
        var closing = day.Date.AddHours(_salon.ClosingHour);
        var step = Math.Max(5, _salon.SlotStepMinutes);
        var now = DateTime.Now;

        var busy = await _context.Appointments.AsNoTracking()
            .Where(a => a.BarberId == barberId && a.Status != AppointmentStatus.Annule && a.StartAt < closing && a.EndAt > opening)
            .Select(a => new { a.StartAt, a.EndAt })
            .ToListAsync(ct);

        for (var start = opening; start.AddMinutes(durationMinutes) <= closing; start = start.AddMinutes(step))
        {
            if (start <= now)
            {
                continue;
            }

            var end = start.AddMinutes(durationMinutes);
            if (!busy.Any(b => b.StartAt < end && start < b.EndAt))
            {
                slots.Add(start);
            }
        }

        return slots;
    }

    // ---------------------------------------------------------------- Création

    public async Task<OperationResult<int>> CreateScheduledAsync(string clientId, int barberId, DateTime startAt, IReadOnlyCollection<int> serviceIds, string? notes, CancellationToken ct = default)
    {
        var (services, serviceError) = await LoadServicesAsync(serviceIds, ct);
        if (serviceError != null)
        {
            return OperationResult<int>.Failure(serviceError);
        }

        if (!await _context.Barbers.AnyAsync(b => b.Id == barberId && b.IsActive, ct))
        {
            return OperationResult<int>.Failure("Le barbier sélectionné est introuvable ou indisponible.");
        }

        var start = TruncateToMinute(startAt);
        var duration = services.Sum(s => s.DurationMinutes);
        var end = start.AddMinutes(duration);

        if (start <= DateTime.Now)
        {
            return OperationResult<int>.Failure("Le créneau doit être dans le futur.");
        }

        if (start < start.Date.AddHours(_salon.OpeningHour) || end > start.Date.AddHours(_salon.ClosingHour))
        {
            return OperationResult<int>.Failure(
                $"Le salon est ouvert de {_salon.OpeningHour:00}h00 à {_salon.ClosingHour:00}h00 (prestation de {duration} min).");
        }

        return await InsertWithConflictCheckAsync(clientId, barberId, start, end, AppointmentType.Scheduled, services, notes, ct);
    }

    public async Task<OperationResult<int>> CreateWalkInAsync(string clientId, IReadOnlyCollection<int> serviceIds, int? preferredBarberId, string? notes, CancellationToken ct = default)
    {
        var (services, serviceError) = await LoadServicesAsync(serviceIds, ct);
        if (serviceError != null)
        {
            return OperationResult<int>.Failure(serviceError);
        }

        var duration = services.Sum(s => s.DurationMinutes);
        var now = DateTime.Now;
        var from = RoundUpToMinutes(now, 5);
        var opening = now.Date.AddHours(_salon.OpeningHour);
        if (from < opening)
        {
            from = opening;
        }

        var barbersQuery = _context.Barbers.AsNoTracking().Where(b => b.IsActive);
        if (preferredBarberId.HasValue)
        {
            barbersQuery = barbersQuery.Where(b => b.Id == preferredBarberId.Value);
        }

        var barberIds = await barbersQuery.Select(b => b.Id).ToListAsync(ct);
        if (barberIds.Count == 0)
        {
            return OperationResult<int>.Failure("Aucun barbier disponible pour le moment.");
        }

        int? bestBarber = null;
        DateTime? bestStart = null;
        foreach (var id in barberIds)
        {
            var candidate = await FindEarliestStartAsync(id, from, duration, ct);
            if (candidate.HasValue && (bestStart == null || candidate < bestStart))
            {
                bestStart = candidate;
                bestBarber = id;
            }
        }

        if (bestBarber == null || bestStart == null)
        {
            return OperationResult<int>.Failure("Plus aucun créneau disponible aujourd'hui. Merci de réserver pour un autre jour.");
        }

        return await InsertWithConflictCheckAsync(
            clientId, bestBarber.Value, bestStart.Value, bestStart.Value.AddMinutes(duration),
            AppointmentType.WalkInQR, services, notes ?? "Réservation rapide en salon (QR Code)", ct);
    }

    // ---------------------------------------------------------------- Statuts

    public async Task<OperationResult> StartAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        var appointment = await _context.Appointments.Include(a => a.Barber).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appointment == null)
        {
            return OperationResult.Failure("Rendez-vous introuvable.");
        }

        if (!isAdmin && appointment.Barber.UserId != actorUserId)
        {
            return OperationResult.Failure("Ce rendez-vous n'est pas assigné à votre planning.");
        }

        if (appointment.Status != AppointmentStatus.EnAttente)
        {
            return OperationResult.Failure("Seul un rendez-vous en attente peut être démarré.");
        }

        appointment.Status = AppointmentStatus.EnCours;
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success("Prestation démarrée.");
    }

    public async Task<OperationResult> CompleteAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);

        var appointment = await _context.Appointments
            .Include(a => a.Barber)
            .Include(a => a.Client)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

        if (appointment == null)
        {
            return OperationResult.Failure("Rendez-vous introuvable.");
        }

        if (!isAdmin && appointment.Barber.UserId != actorUserId)
        {
            return OperationResult.Failure("Seul le barbier assigné peut valider cette prestation.");
        }

        if (appointment.Status is AppointmentStatus.Termine or AppointmentStatus.Annule)
        {
            return OperationResult.Failure("Cette prestation est déjà clôturée.");
        }

        var nowUtc = DateTime.UtcNow;
        appointment.Status = AppointmentStatus.Termine;
        appointment.ValidatedByBarberAt = nowUtc;
        appointment.Client.LastVisitAt = nowUtc;
        await _context.SaveChangesAsync(ct);

        // Fidélité et parrainage rejoignent la transaction courante.
        var loyalty = await _loyaltyService.RecordValidatedAppointmentAsync(appointment.Id, ct);
        var referral = await _referralService.ProcessFirstValidatedAppointmentAsync(appointment.ClientId, appointment.Id, ct);

        await transaction.CommitAsync(ct);

        var messages = new List<string> { $"Prestation de {appointment.Client.FullName} validée." };
        if (!string.IsNullOrWhiteSpace(loyalty.Message)) messages.Add(loyalty.Message);
        if (referral.Succeeded && !string.IsNullOrWhiteSpace(referral.Message)) messages.Add(referral.Message);

        return OperationResult.Success(string.Join(" ", messages));
    }

    public async Task<OperationResult> CancelAsync(int appointmentId, string actorUserId, bool isAdmin, CancellationToken ct = default)
    {
        var appointment = await _context.Appointments.Include(a => a.Barber).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appointment == null)
        {
            return OperationResult.Failure("Rendez-vous introuvable.");
        }

        var isOwnerClient = appointment.ClientId == actorUserId;
        var isAssignedBarber = appointment.Barber.UserId == actorUserId;
        if (!isAdmin && !isOwnerClient && !isAssignedBarber)
        {
            return OperationResult.Failure("Vous n'êtes pas autorisé à annuler ce rendez-vous.");
        }

        if (appointment.Status is AppointmentStatus.Termine or AppointmentStatus.Annule)
        {
            return OperationResult.Failure("Ce rendez-vous est déjà clôturé.");
        }

        if (isOwnerClient && !isAdmin && !isAssignedBarber &&
            (appointment.Status != AppointmentStatus.EnAttente || appointment.StartAt <= DateTime.Now))
        {
            return OperationResult.Failure("Un rendez-vous commencé ou passé ne peut plus être annulé par le client.");
        }

        appointment.Status = AppointmentStatus.Annule;
        await _context.SaveChangesAsync(ct);
        return OperationResult.Success("Rendez-vous annulé.");
    }

    // ---------------------------------------------------------------- Helpers

    private async Task<OperationResult<int>> InsertWithConflictCheckAsync(
        string clientId, int barberId, DateTime start, DateTime end, AppointmentType type,
        List<ServiceItem> services, string? notes, CancellationToken ct)
    {
        if (!await _context.Users.AnyAsync(u => u.Id == clientId, ct))
        {
            return OperationResult<int>.Failure("Client introuvable.");
        }

        // Serializable : vérification + insertion atomiques contre les réservations concurrentes.
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        if (await OverlappingQuery(barberId, start, end, null).AnyAsync(ct))
        {
            return OperationResult<int>.Failure("Ce barbier est déjà réservé sur ce créneau. Merci d'en choisir un autre.");
        }

        var clientBusy = await _context.Appointments.AnyAsync(a =>
            a.ClientId == clientId && a.Status != AppointmentStatus.Annule && a.Status != AppointmentStatus.Termine &&
            a.StartAt < end && start < a.EndAt, ct);
        if (clientBusy)
        {
            return OperationResult<int>.Failure("Vous avez déjà un rendez-vous sur ce créneau.");
        }

        var appointment = new Appointment
        {
            ClientId = clientId,
            BarberId = barberId,
            StartAt = start,
            EndAt = end,
            Type = type,
            Status = AppointmentStatus.EnAttente,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        foreach (var service in services)
        {
            appointment.AppointmentServices.Add(new AppointmentService
            {
                ServiceItemId = service.Id,
                UnitPrice = service.Price
            });
        }

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        _logger.LogInformation("RDV {Id} créé ({Type}) barbier {BarberId} {Start:g}-{End:t}",
            appointment.Id, type, barberId, start, end);

        return OperationResult<int>.Success(appointment.Id,
            $"Rendez-vous confirmé le {start:dd/MM/yyyy} à {start:HH\\:mm} (fin prévue {end:HH\\:mm}).");
    }

    private IQueryable<Appointment> OverlappingQuery(int barberId, DateTime start, DateTime end, int? excludeId) =>
        _context.Appointments.Where(a =>
            a.BarberId == barberId &&
            a.Status != AppointmentStatus.Annule &&
            a.StartAt < end && start < a.EndAt &&
            (excludeId == null || a.Id != excludeId));

    private async Task<DateTime?> FindEarliestStartAsync(int barberId, DateTime from, int duration, CancellationToken ct)
    {
        var dayEnd = from.Date.AddHours(_salon.ClosingHour);
        var busy = await _context.Appointments.AsNoTracking()
            .Where(a => a.BarberId == barberId && a.Status != AppointmentStatus.Annule && a.EndAt > from && a.StartAt < dayEnd)
            .OrderBy(a => a.StartAt)
            .Select(a => new { a.StartAt, a.EndAt })
            .ToListAsync(ct);

        var candidate = from;
        foreach (var slot in busy)
        {
            if (candidate.AddMinutes(duration) <= slot.StartAt)
            {
                break;
            }
            if (slot.EndAt > candidate)
            {
                candidate = slot.EndAt;
            }
        }

        return candidate.AddMinutes(duration) <= dayEnd ? candidate : null;
    }

    private async Task<(List<ServiceItem> Services, string? Error)> LoadServicesAsync(IReadOnlyCollection<int>? serviceIds, CancellationToken ct)
    {
        var ids = serviceIds?.Distinct().ToList() ?? new List<int>();
        if (ids.Count == 0)
        {
            return (new List<ServiceItem>(), "Veuillez sélectionner au moins une prestation.");
        }

        var services = await _context.ServiceItems.AsNoTracking()
            .Where(s => ids.Contains(s.Id) && s.IsActive)
            .ToListAsync(ct);

        return services.Count != ids.Count
            ? (services, "Une ou plusieurs prestations sont invalides ou inactives.")
            : (services, null);
    }

    private static IQueryable<Appointment> WithDetails(IQueryable<Appointment> query) =>
        query.Include(a => a.Client)
             .Include(a => a.Barber)
             .Include(a => a.AppointmentServices).ThenInclude(x => x.ServiceItem);

    private static DateTime TruncateToMinute(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);

    private static DateTime RoundUpToMinutes(DateTime value, int minutes)
    {
        var truncated = TruncateToMinute(value);
        var remainder = truncated.Minute % minutes;
        return remainder == 0 && truncated == value ? truncated : truncated.AddMinutes(minutes - remainder);
    }
}
