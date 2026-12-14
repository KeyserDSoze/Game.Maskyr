namespace Game.Maskyr.Domains.Matchmaking;

public sealed record MatchHistoryEntry(Guid MatchId,string Mode,string Kind,string State,DateTimeOffset ClosedAt,
    int? Score,string? Outcome,int AwardedXp,long? TotalXpAfter)
{
    public bool HasScore=>Score.HasValue;
    public bool HasTotalXpAfter=>TotalXpAfter.HasValue;
}

public sealed record MatchHistoryPage(IReadOnlyList<MatchHistoryEntry> Items);

public sealed record ModeStatistics(string Mode,string Kind,long Completed,long Aborted,long Scored,
    long Victories,long Defeats,long Draws,long TotalScore,int? BestScore,long AwardedXp)
{
    public bool HasBestScore=>BestScore.HasValue;
}

public sealed record PlayerStatistics(IReadOnlyList<ModeStatistics> Modes);
