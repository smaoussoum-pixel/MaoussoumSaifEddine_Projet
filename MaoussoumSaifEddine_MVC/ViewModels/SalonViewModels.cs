using System.ComponentModel.DataAnnotations;

namespace MaoussoumSaifEddine_MVC.ViewModels;

public class SalonQrViewModel
{
    public string SalonName { get; set; } = string.Empty;
    public string WalkInUrl { get; set; } = string.Empty;
    public string RegisterUrl { get; set; } = string.Empty;
    public string QrDataUri { get; set; } = string.Empty;
    public string SavedQrImagePath { get; set; } = string.Empty;
    public int OpeningHour { get; set; }
    public int ClosingHour { get; set; }
    public int FreeBeardThreshold { get; set; }
    public int FreeCutThreshold { get; set; }
}

public class WalkInBookingViewModel
{
    [Display(Name = "Barbier souhaité (optionnel)")]
    public int? PreferredBarberId { get; set; }

    [Required(ErrorMessage = "Veuillez sélectionner au moins une prestation.")]
    [MinLength(1, ErrorMessage = "Veuillez sélectionner au moins une prestation.")]
    [Display(Name = "Prestations")]
    public List<int> SelectedServiceIds { get; set; } = new();

    [StringLength(500, ErrorMessage = "Les notes ne peuvent pas dépasser 500 caractères.")]
    [Display(Name = "Remarques (optionnel)")]
    public string? Notes { get; set; }

    public List<BarberSummaryViewModel> Barbers { get; set; } = new();
    public List<ServiceSummaryViewModel> Services { get; set; } = new();
}
