namespace Game.Maskyr.Domains.Progression;

// Provisional allocation abuse guard, independent of XP and seasonal results.
// A null opponent denotes total issued allocations for this player.
public sealed record RankedExposure(Guid Player,Guid? Opponent,long Count);
public sealed record RankedQueueCandidate(Guid Player,int Rating,DateTimeOffset JoinedAt);

public static class RankedRosterRules
{
    public const int RosterSize=4,PoolLimit=16,PlayerLimit=12,PairLimit=4;
    public static readonly TimeSpan Window=TimeSpan.FromHours(1);

    public static bool ValidPool(IReadOnlyList<Guid>? candidates)=>
        candidates is {Count:>=RosterSize and <=PoolLimit}&&
        candidates.All(p=>p!=Guid.Empty)&&candidates.Distinct().Count()==candidates.Count;

    private static (Guid,Guid) Pair(Guid a,Guid b)=>a.CompareTo(b)<0?(a,b):(b,a);

    // Ordered candidate pool (oldest/priority first). Enumerate at most C(16,4)=1820
    // combinations; return the lexicographically earliest feasible index tuple.
    public static Guid[]? Select(IReadOnlyList<Guid> candidates,IReadOnlyList<RankedExposure> exposure)=>
        SelectCore(candidates,exposure,null);

    public static Guid[]? SelectBalanced(IReadOnlyList<RankedQueueCandidate> candidates,IReadOnlyList<RankedExposure> exposure,DateTimeOffset now)
    {
        if(candidates is null||candidates.Count<RosterSize||candidates.Count>PoolLimit)return null;
        if(candidates.Any(c=>c is null||!RankedRatingRules.Valid(c.Rating)||c.JoinedAt>now))
            throw new ArgumentException("Invalid ranked queue candidate.",nameof(candidates));
        var ids=candidates.Select(c=>c.Player).ToArray();
        if(!ValidPool(ids))return null;
        var byPlayer=candidates.ToDictionary(c=>c.Player);
        bool Balanced(Guid[] roster)
        {
            var members=roster.Select(id=>byPlayer[id]).ToArray();
            // The youngest selected intent determines tolerance: no newcomer is
            // placed into a widened match solely because another player waited.
            var waited=now-members.Max(c=>c.JoinedAt);
            int spread=waited>=TimeSpan.FromSeconds(60)?600:waited>=TimeSpan.FromSeconds(30)?300:150;
            return members.Max(c=>c.Rating)-members.Min(c=>c.Rating)<=spread;
        }
        return SelectCore(ids,exposure,Balanced);
    }

    private static Guid[]? SelectCore(IReadOnlyList<Guid> candidates,IReadOnlyList<RankedExposure> exposure,Func<Guid[],bool>? compatibleRoster)
    {
        if(!ValidPool(candidates))return null;
        var totals=new Dictionary<Guid,long>();
        var pairs=new Dictionary<(Guid,Guid),long>();
        foreach(var row in exposure)
        {
            if(row.Player==Guid.Empty||row.Count<0||row.Opponent==row.Player||row.Opponent==Guid.Empty)
                throw new ArgumentException("Invalid ranked exposure.",nameof(exposure));
            if(row.Opponent is { } opponent)
            {
                var pair=Pair(row.Player,opponent);
                if(!pairs.TryAdd(pair,row.Count))throw new ArgumentException("Duplicate ranked pair.",nameof(exposure));
            }
            else if(!totals.TryAdd(row.Player,row.Count))
                throw new ArgumentException("Duplicate ranked player.",nameof(exposure));
        }
        var eligible=candidates.Where(p=>totals.GetValueOrDefault(p)<PlayerLimit).ToArray();
        bool Compatible(Guid a,Guid b)=>pairs.GetValueOrDefault(Pair(a,b))<PairLimit;
        for(int a=0;a<eligible.Length-3;a++)
        for(int b=a+1;b<eligible.Length-2;b++)
        {
            if(!Compatible(eligible[a],eligible[b]))continue;
            for(int c=b+1;c<eligible.Length-1;c++)
            {
                if(!Compatible(eligible[a],eligible[c])||!Compatible(eligible[b],eligible[c]))continue;
                for(int d=c+1;d<eligible.Length;d++)
                    if(Compatible(eligible[a],eligible[d])&&Compatible(eligible[b],eligible[d])&&Compatible(eligible[c],eligible[d]))
                    {
                        Guid[] roster=[eligible[a],eligible[b],eligible[c],eligible[d]];
                        if(compatibleRoster is null||compatibleRoster(roster))return roster;
                    }
            }
        }
        return null;
    }
}
