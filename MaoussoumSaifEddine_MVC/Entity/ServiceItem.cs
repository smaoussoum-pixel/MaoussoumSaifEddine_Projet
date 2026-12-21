using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MaoussoumSaifEddine_MVC.Entity;

public class ServiceItem
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom de la prestation est obligatoire.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(0, 10000, ErrorMessage = "Le prix doit être positif.")]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    [Range(5, 240, ErrorMessage = "La durée doit être comprise entre 5 et 240 minutes.")]
    public int DurationMinutes { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation properties (relation N-N via AppointmentService)
    public ICollection<AppointmentService> AppointmentServices { get; set; } = new List<AppointmentService>();
}
