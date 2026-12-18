namespace Game.Maskyr.Domains.Matchmaking;

// Deliberately separate from ranked eligibility. Transport conformance tests keep
// these stable IDs aligned with the portable Unity rules catalog.
public static class PracticeModes
{
    public const string Default="deathmatch";
    public static IReadOnlyList<string> Ids {get;}=Array.AsReadOnly(new[]{Default,"wanted","assassinate","manhunt"});
    public static bool Supports(string? id)=>id is not null&&Ids.Contains(id,StringComparer.Ordinal);
}
