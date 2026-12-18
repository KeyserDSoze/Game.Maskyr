namespace Game.Maskyr.Domains.Progression;

public sealed record RankedSeasonView(string State,string? SeasonKey=null,DateTimeOffset? StartsAt=null,DateTimeOffset? EndsAt=null,
    long Played=0,long Victories=0,long Defeats=0,long Draws=0,long Points=0,long? Position=null,long Participants=0)
{
    public bool HasPosition=>Position.HasValue;
}

public sealed record RankedSeasonHistory(IReadOnlyList<RankedSeasonView> Items);

public static class RankedSeasonRules
{
    public const int HistoryLimit=12;
    public static bool ValidKey(string? key)=>key is {Length:>=1 and <=64}&&
        key[0]>='a'&&key[0]<='z'&&key.All(c=>c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
    public static bool ValidWindow(DateTimeOffset start,DateTimeOffset end)=>end>start&&end-start<=TimeSpan.FromDays(180);
}
