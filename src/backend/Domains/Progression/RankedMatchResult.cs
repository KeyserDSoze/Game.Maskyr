namespace Game.Maskyr.Domains.Progression;

public sealed record RankedScore(int Slot,int Score);
public sealed record RankedAward(int Slot,Guid PlayerId,int Score,string Outcome,int AwardedXp,long? TotalXpAfter);
