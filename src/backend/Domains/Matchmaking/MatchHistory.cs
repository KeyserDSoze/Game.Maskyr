namespace Game.Maskyr.Domains.Matchmaking;

public sealed record MatchHistoryEntry(Guid MatchId,string Mode,string Kind,string State,DateTimeOffset ClosedAt,
    int? Score,string? Outcome,int AwardedXp,long? TotalXpAfter)
{
    public bool HasScore=>Score.HasValue;
}

public sealed record MatchHistoryPage(IReadOnlyList<MatchHistoryEntry> Items);
