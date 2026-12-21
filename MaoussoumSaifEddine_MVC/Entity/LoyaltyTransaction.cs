using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class LoyaltyTransaction
{
    public int Id { get; set; }

    [Required]
    [StringLength(450)]
    public string ClientId { get; set; } = string.Empty;

    public int? AppointmentId { get; set; }

    [Required]
    public LoyaltyTransactionType Type { get; set; }

    public int CountDelta { get; set; }

    [Required]
    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ApplicationUser Client { get; set; } = null!;
    public Appointment? Appointment { get; set; }
}
