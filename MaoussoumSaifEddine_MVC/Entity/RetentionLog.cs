using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class RetentionLog
{
    public int Id { get; set; }

    [Required]
    [StringLength(450)]
    public string ClientId { get; set; } = string.Empty;

    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    [Required]
    public RetentionChannel Channel { get; set; } = RetentionChannel.Log;

    [Required]
    [StringLength(1000)]
    public string Message { get; set; } = string.Empty;

    [Range(0, 36500)]
    public int DaysInactive { get; set; }

    // Navigation properties
    public ApplicationUser Client { get; set; } = null!;
}
