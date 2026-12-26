namespace MaoussoumSaifEddine_MVC.Models;

/// <summary>Section "Salon" d'appsettings.json.</summary>
public class SalonOptions
{
    public const string SectionName = "Salon";

    public string Name { get; set; } = "Maoussoum Barber Shop";
    public string PublicBaseUrl { get; set; } = string.Empty;
    public int OpeningHour { get; set; } = 9;
    public int ClosingHour { get; set; } = 21;
    public int SlotStepMinutes { get; set; } = 15;
}

/// <summary>Section "Loyalty" : seuils de fidélité progressive.</summary>
public class LoyaltyOptions
{
    public const string SectionName = "Loyalty";

    public int FreeBeardThreshold { get; set; } = 5;
    public int FreeCutThreshold { get; set; } = 10;
}

/// <summary>Section "Retention" : relance automatique des clients inactifs.</summary>
public class RetentionOptions
{
    public const string SectionName = "Retention";

    public bool Enabled { get; set; } = true;
    public int InactivityDays { get; set; } = 14;
    public int CooldownDays { get; set; } = 14;
    public int CheckIntervalMinutes { get; set; } = 60;
    public int InitialDelaySeconds { get; set; } = 30;
}

/// <summary>Section "Uploads" : validation stricte des portraits importés.</summary>
public class UploadOptions
{
    public const string SectionName = "Uploads";

    private static readonly string[] DefaultExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    public long MaxPortraitSizeBytes { get; set; } = 5 * 1024 * 1024;
    public string[] AllowedExtensions { get; set; } = Array.Empty<string>();
    public string PortraitFolder { get; set; } = "uploads/portraits";

    public IReadOnlyCollection<string> EffectiveExtensions =>
        AllowedExtensions is { Length: > 0 }
            ? AllowedExtensions.Select(e => e.Trim().ToLowerInvariant()).ToArray()
            : DefaultExtensions;
}

/// <summary>Section "AzureOpenAI" : fournisseur IA optionnel (fallback local sinon).</summary>
public class AzureOpenAIOptions
{
    public const string SectionName = "AzureOpenAI";

    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = "2024-06-01";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Endpoint) &&
        !string.IsNullOrWhiteSpace(ApiKey) &&
        !string.IsNullOrWhiteSpace(DeploymentName);
}
