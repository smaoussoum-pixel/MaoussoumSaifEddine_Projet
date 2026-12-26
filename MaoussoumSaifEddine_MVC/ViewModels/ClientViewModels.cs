using System.ComponentModel.DataAnnotations;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;

namespace MaoussoumSaifEddine_MVC.ViewModels;

public class ClientDashboardViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string ReferralCode { get; set; } = string.Empty;
    public string ReferralShareUrl { get; set; } = string.Empty;
    public DateTime? LastVisitAt { get; set; }

    // Fidélité
    public int TotalValidatedCuts { get; set; }
    public int FreeBeardThreshold { get; set; }
    public int FreeCutThreshold { get; set; }
    public int CyclePosition { get; set; }
    public int CutsBeforeFreeBeard { get; set; }
    public int CutsBeforeFreeCut { get; set; }
    public int AvailableFreeBeards { get; set; }
    public int AvailableFreeCuts { get; set; }

    public List<LoyaltyTransactionItemViewModel> RecentTransactions { get; set; } = new();
    public List<AppointmentCardViewModel> UpcomingAppointments { get; set; } = new();
    public List<ReferralItemViewModel> SentReferrals { get; set; } = new();
    public string? ReferredByName { get; set; }
    public ReferralStatus? ReceivedReferralStatus { get; set; }
}

public class LoyaltyTransactionItemViewModel
{
    public DateTime CreatedAt { get; set; }
    public LoyaltyTransactionType Type { get; set; }
    public int CountDelta { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class ReferralItemViewModel
{
    public int Id { get; set; }
    public string ReferrerName { get; set; } = string.Empty;
    public string RefereeName { get; set; } = string.Empty;
    public string RefereeEmail { get; set; } = string.Empty;
    public ReferralStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RewardedAt { get; set; }
}

public class AppointmentCardViewModel
{
    public int Id { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string? ClientPhone { get; set; }
    public string BarberName { get; set; } = string.Empty;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public AppointmentType Type { get; set; }
    public AppointmentStatus Status { get; set; }
    public DateTime? ValidatedByBarberAt { get; set; }
    public string? Notes { get; set; }
    public List<string> ServiceNames { get; set; } = new();
    public decimal TotalPrice { get; set; }
    public bool CanClientCancel => Status == AppointmentStatus.EnAttente && StartAt > DateTime.Now;
}

public class BookAppointmentViewModel
{
    [Required(ErrorMessage = "Veuillez choisir un barbier.")]
    [Display(Name = "Barbier")]
    public int BarberId { get; set; }

    [Required(ErrorMessage = "Veuillez choisir une date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Date")]
    public DateTime Date { get; set; } = DateTime.Today.AddDays(1);

    [Required(ErrorMessage = "Veuillez choisir une heure.")]
    [Display(Name = "Heure de début")]
    public string Time { get; set; } = "10:00";

    [Required(ErrorMessage = "Veuillez sélectionner au moins une prestation.")]
    [MinLength(1, ErrorMessage = "Veuillez sélectionner au moins une prestation.")]
    [Display(Name = "Prestations")]
    public List<int> SelectedServiceIds { get; set; } = new();

    [StringLength(500, ErrorMessage = "Les notes ne peuvent pas dépasser 500 caractères.")]
    [Display(Name = "Notes pour le barbier (optionnel)")]
    public string? Notes { get; set; }

    public int OpeningHour { get; set; } = 9;
    public int ClosingHour { get; set; } = 21;
    public List<BarberSummaryViewModel> Barbers { get; set; } = new();
    public List<ServiceSummaryViewModel> Services { get; set; } = new();
    public List<DateTime> SuggestedSlots { get; set; } = new();
}

public class ClientAppointmentsViewModel
{
    public List<AppointmentCardViewModel> Appointments { get; set; } = new();
}

public class HairstyleAiViewModel
{
    [Required(ErrorMessage = "Veuillez importer une photo portrait.")]
    [Display(Name = "Photo portrait (JPG, PNG, WEBP — max 5 Mo)")]
    public IFormFile? Portrait { get; set; }

    [Display(Name = "Forme du visage")]
    public string FaceShape { get; set; } = "Auto";

    [StringLength(200, ErrorMessage = "Le style souhaité ne peut pas dépasser 200 caractères.")]
    [Display(Name = "Style souhaité ou inspiration (optionnel)")]
    public string? RequestedStyle { get; set; }

    public List<string> AvailableFaceShapes { get; set; } = new();
    public HairstyleHistoryItemViewModel? LatestGeneration { get; set; }
    public List<HairstyleHistoryItemViewModel> History { get; set; } = new();
}

public class HairstyleHistoryItemViewModel
{
    public int Id { get; set; }
    public string SourceImagePath { get; set; } = string.Empty;
    public string FaceShape { get; set; } = string.Empty;
    public string? RequestedStyle { get; set; }
    public string ProviderUsed { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<HairstyleSuggestion> Suggestions { get; set; } = new();
}
