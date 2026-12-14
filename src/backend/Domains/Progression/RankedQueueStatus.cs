namespace Game.Maskyr.Domains.Progression;

public sealed record RankedQueueStatus(string State,DateTimeOffset? ExpiresAt=null);

public static class RankedQueueRules
{
    public const int LeaseSeconds=90,Capacity=128;
}
