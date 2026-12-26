using MaoussoumSaifEddine_MVC.Entity;

namespace MaoussoumSaifEddine_MVC.Models;

/// <summary>Type de récompense fidélité consommable.</summary>
public enum RewardKind
{
    FreeBeard = 0,
    FreeCut = 1
}

/// <summary>Résultat du traitement fidélité après validation d'une prestation.</summary>
public class LoyaltyProcessResult
{
    public bool Processed { get; init; }
    public int TotalValidatedCuts { get; init; }
    public LoyaltyTransactionType? RewardEarned { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Synthèse fidélité d'un client (tableau de bord).</summary>
public class LoyaltySummary
{
    public int TotalValidatedCuts { get; init; }
    public int FreeBeardThreshold { get; init; }
    public int FreeCutThreshold { get; init; }

    /// <summary>Position dans le cycle courant (0..FreeCutThreshold-1).</summary>
    public int CyclePosition { get; init; }

    public int CutsBeforeFreeBeard { get; init; }
    public int CutsBeforeFreeCut { get; init; }
    public int AvailableFreeBeards { get; init; }
    public int AvailableFreeCuts { get; init; }

    public IReadOnlyList<LoyaltyTransaction> RecentTransactions { get; init; } = Array.Empty<LoyaltyTransaction>();
}

/// <summary>Client éligible à une relance d'inactivité.</summary>
public class RetentionCandidate
{
    public string ClientId { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public DateTime? LastVisitAt { get; init; }
    public int DaysInactive { get; init; }
}

/// <summary>Bilan d'une exécution de la relance J+14.</summary>
public class RetentionRunResult
{
    public DateTime RunAt { get; init; } = DateTime.UtcNow;
    public bool Manual { get; init; }
    public int CandidatesFound { get; init; }
    public int NotificationsSent { get; init; }
    public IReadOnlyList<string> Recipients { get; init; } = Array.Empty<string>();
}

/// <summary>Proposition de coupe générée (IA ou fallback local).</summary>
public class HairstyleSuggestion
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string WhyItFits { get; set; } = string.Empty;
    public string MaintenanceLevel { get; set; } = "Moyen";
    public string RecommendedService { get; set; } = string.Empty;
}
