using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.Entity;

public class Barber
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom du barbier est obligatoire.")]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "La spécialité est obligatoire.")]
    [StringLength(150)]
    public string Specialty { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [Required]
    [StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    // Navigation properties
    public ApplicationUser User { get; set; } = null!;
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
