using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MaoussoumSaifEddine_MVC.Entity;

public class AppointmentService
{
    [Required]
    public int AppointmentId { get; set; }

    [Required]
    public int ServiceItemId { get; set; }

    [Range(0, 10000)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal UnitPrice { get; set; }

    // Navigation properties
    public Appointment Appointment { get; set; } = null!;
    public ServiceItem ServiceItem { get; set; } = null!;
}
