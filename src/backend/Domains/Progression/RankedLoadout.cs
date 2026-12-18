namespace Game.Maskyr.Domains.Progression;

public sealed record RankedLoadout(int Slot,Guid PlayerId,string PolicyVersion,string CharacterId,IReadOnlyList<string> Skills);
