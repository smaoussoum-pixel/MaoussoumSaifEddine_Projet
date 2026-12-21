using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class Referral
{
    public int Id { get; set; }

    [Required]
    [StringLength(450)]
    public string ReferrerId { get; set; } = string.Empty;

    [Required]
    [StringLength(450)]
    public string RefereeId { get; set; } = string.Empty;

    [Required]
    public ReferralStatus Status { get; set; } = ReferralStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? RewardedAt { get; set; }

    // Navigation properties
    public ApplicationUser Referrer { get; set; } = null!;
    public ApplicationUser Referee { get; set; } = null!;
}
