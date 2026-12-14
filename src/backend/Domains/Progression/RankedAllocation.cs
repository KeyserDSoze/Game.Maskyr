namespace Game.Maskyr.Domains.Progression;

// Internal orchestration result. Never serialize this envelope to a player client.
public sealed record RankedAllocation(RankedRunGrant Grant,IReadOnlyList<RankedLoadout> Loadouts);
