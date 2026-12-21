using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class Appointment
{
    public int Id { get; set; }

    [Required]
    [StringLength(450)]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    public int BarberId { get; set; }

    [Required]
    public DateTime StartAt { get; set; }

    [Required]
    public DateTime EndAt { get; set; }

    [Required]
    public AppointmentType Type { get; set; } = AppointmentType.Scheduled;

    [Required]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.EnAttente;

    public DateTime? ValidatedByBarberAt { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ApplicationUser Client { get; set; } = null!;
    public Barber Barber { get; set; } = null!;
    public ICollection<AppointmentService> AppointmentServices { get; set; } = new List<AppointmentService>();
    public ICollection<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new List<LoyaltyTransaction>();
}
