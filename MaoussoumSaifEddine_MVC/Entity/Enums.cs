namespace MaoussoumSaifEddine_MVC.Entity;

public enum AppointmentType
{
    Scheduled = 0,
    WalkInQR = 1
}

public enum AppointmentStatus
{
    EnAttente = 0,
    EnCours = 1,
    Termine = 2,
    Annule = 3
}

public enum LoyaltyTransactionType
{
    CutValidated = 0,
    FreeBeardEarned = 1,
    FreeCutEarned = 2,
    RewardUsed = 3
}

public enum ReferralStatus
{
    Pending = 0,
    Rewarded = 1,
    Rejected = 2
}

public enum RetentionChannel
{
    Email = 0,
    Log = 1
}
