using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace MaoussoumSaifEddine_MVC.Entity;

public class ApplicationUser : IdentityUser
{
    [Required(ErrorMessage = "Le nom complet est obligatoire.")]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Numéro de téléphone invalide.")]
    [StringLength(25)]
    public override string? PhoneNumber { get; set; }

    [Required]
    [StringLength(20)]
    public string ReferralCode { get; set; } = string.Empty;

    [StringLength(450)]
    public string? ReferredByUserId { get; set; }

    public DateTime? LastVisitAt { get; set; }

    public bool MarketingOptIn { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ApplicationUser? ReferredByUser { get; set; }
    public ICollection<ApplicationUser> ReferredUsers { get; set; } = new List<ApplicationUser>();

    public Barber? BarberProfile { get; set; }
    public ICollection<Appointment> ClientAppointments { get; set; } = new List<Appointment>();
    public ICollection<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new List<LoyaltyTransaction>();
    public ICollection<Referral> ReferralsSent { get; set; } = new List<Referral>();
    public ICollection<Referral> ReferralsReceived { get; set; } = new List<Referral>();
    public ICollection<HairstyleGeneration> HairstyleGenerations { get; set; } = new List<HairstyleGeneration>();
    public ICollection<RetentionLog> RetentionLogs { get; set; } = new List<RetentionLog>();
}
