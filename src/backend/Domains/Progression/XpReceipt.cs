namespace Game.Maskyr.Domains.Progression;

/// <summary>The original committed award for one player in one completed match.</summary>
public sealed record XpReceipt(Guid MatchId, Guid PlayerId, MatchOutcome Outcome,
    string PolicyVersion, int AwardedXp, long TotalXpAfter);
