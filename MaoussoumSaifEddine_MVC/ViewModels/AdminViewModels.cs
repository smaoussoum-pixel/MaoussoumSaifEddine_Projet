using System.ComponentModel.DataAnnotations;
using MaoussoumSaifEddine_MVC.Entity;
using MaoussoumSaifEddine_MVC.Models;

namespace MaoussoumSaifEddine_MVC.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalClients { get; set; }
    public int ActiveBarbers { get; set; }
    public int TotalBarbers { get; set; }
    public int ActiveServices { get; set; }
    public int TodayAppointments { get; set; }
    public int PendingAppointments { get; set; }
    public int CompletedAppointments { get; set; }
    public decimal CompletedRevenue { get; set; }
    public int PendingReferrals { get; set; }
    public int RewardedReferrals { get; set; }
    public int EligibleRetentionClients { get; set; }
    public int TotalRetentionLogs { get; set; }
    public int TotalAiGenerations { get; set; }

    public List<AppointmentCardViewModel> TodaySchedule { get; set; } = new();
}

public class AdminServicesListViewModel
{
    public List<ServiceSummaryViewModel> Services { get; set; } = new();
}

public class ServiceFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom de la prestation est obligatoire.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
    [Display(Name = "Nom de la prestation")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "La description ne peut pas dépasser 500 caractères.")]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Le prix est obligatoire.")]
    [Range(0, 10000, ErrorMessage = "Le prix doit être compris entre 0 et 10 000 MAD.")]
    [Display(Name = "Prix (MAD)")]
    public decimal Price { get; set; } = 100m;

    [Required(ErrorMessage = "La durée est obligatoire.")]
    [Range(5, 240, ErrorMessage = "La durée doit être comprise entre 5 et 240 minutes.")]
    [Display(Name = "Durée (minutes)")]
    public int DurationMinutes { get; set; } = 30;

    [Display(Name = "Prestation active")]
    public bool IsActive { get; set; } = true;
}

public class AdminBarbersListViewModel
{
    public List<AdminBarberItemViewModel> Barbers { get; set; } = new();
}

public class AdminBarberItemViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    public int TotalAppointments { get; set; }
}

public class CreateBarberViewModel
{
    [Required(ErrorMessage = "Le nom complet est obligatoire.")]
    [StringLength(120, MinimumLength = 2)]
    [Display(Name = "Nom complet")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "L'adresse email est obligatoire.")]
    [EmailAddress(ErrorMessage = "Format d'email invalide.")]
    [Display(Name = "Email de connexion")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Numéro de téléphone invalide.")]
    [StringLength(25)]
    [Display(Name = "Téléphone")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Le mot de passe initial est obligatoire.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Minimum 6 caractères (1 majuscule, 1 minuscule, 1 chiffre).")]
    [DataType(DataType.Password)]
    [Display(Name = "Mot de passe initial")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "La spécialité est obligatoire.")]
    [StringLength(150)]
    [Display(Name = "Spécialité")]
    public string Specialty { get; set; } = string.Empty;

    [Display(Name = "Barbier actif")]
    public bool IsActive { get; set; } = true;
}

public class EditBarberViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom complet est obligatoire.")]
    [StringLength(120, MinimumLength = 2)]
    [Display(Name = "Nom complet")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "La spécialité est obligatoire.")]
    [StringLength(150)]
    [Display(Name = "Spécialité")]
    public string Specialty { get; set; } = string.Empty;

    [Display(Name = "Barbier actif")]
    public bool IsActive { get; set; } = true;

    public string Email { get; set; } = string.Empty;
}

public class AdminReferralsViewModel
{
    public List<ReferralItemViewModel> Referrals { get; set; } = new();
}

public class AdminRetentionViewModel
{
    public int InactivityDays { get; set; }
    public int CooldownDays { get; set; }
    public List<RetentionCandidate> EligibleClients { get; set; } = new();
    public List<RetentionLogItemViewModel> Logs { get; set; } = new();
}

public class RetentionLogItemViewModel
{
    public int Id { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string ClientEmail { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
    public RetentionChannel Channel { get; set; }
    public int DaysInactive { get; set; }
    public string Message { get; set; } = string.Empty;
}
