namespace MaoussoumSaifEddine_MVC.ViewModels;

public class BarberScheduleViewModel
{
    public DateTime SelectedDate { get; set; } = DateTime.Today;
    public int? SelectedBarberId { get; set; }
    public string BarberName { get; set; } = string.Empty;
    public bool IsAdminView { get; set; }

    public int EnAttenteCount { get; set; }
    public int EnCoursCount { get; set; }
    public int TermineCount { get; set; }
    public int AnnuleCount { get; set; }

    public List<BarberSummaryViewModel> AllBarbers { get; set; } = new();
    public List<AppointmentCardViewModel> Appointments { get; set; } = new();
}
