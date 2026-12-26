namespace MaoussoumSaifEddine_MVC.ViewModels;

public class HomeIndexViewModel
{
    public string SalonName { get; set; } = string.Empty;
    public int OpeningHour { get; set; }
    public int ClosingHour { get; set; }
    public int FreeBeardThreshold { get; set; }
    public int FreeCutThreshold { get; set; }
    public List<ServiceSummaryViewModel> Services { get; set; } = new();
    public List<BarberSummaryViewModel> Barbers { get; set; } = new();
}

public class ServiceSummaryViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int DurationMinutes { get; set; }
    public bool IsActive { get; set; }
}

public class BarberSummaryViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
