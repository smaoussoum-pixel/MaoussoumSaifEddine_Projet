using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class HairstyleGeneration
{
    public int Id { get; set; }

    [Required]
    [StringLength(450)]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string SourceImagePath { get; set; } = string.Empty;

    [Required]
    [StringLength(60)]
    public string FaceShape { get; set; } = string.Empty;

    [StringLength(200)]
    public string? RequestedStyle { get; set; }

    [Required]
    public string GeneratedSuggestionsJson { get; set; } = "[]";

    [Required]
    [StringLength(80)]
    public string ProviderUsed { get; set; } = "LocalFallback";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ApplicationUser Client { get; set; } = null!;
}
