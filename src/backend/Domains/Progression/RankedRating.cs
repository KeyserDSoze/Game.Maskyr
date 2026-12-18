namespace Game.Maskyr.Domains.Progression;

public sealed record RankedRatingInput(int Slot,int Rating,int Score);
public sealed record RankedRatingAdjustment(int Slot,int Before,int After);
public sealed record RankedRatingView(string PolicyVersion,int Rating,long Played,string Tier);
public sealed record RankedRatingChange(Guid MatchId,string PolicyVersion,int Before,int After,long PlayedAfter)
{
    public int Delta=>After-Before;
}

public sealed record RankedRatingHistoryItem(Guid MatchId,string PolicyVersion,int Before,int After,long PlayedAfter,DateTimeOffset ClosedAt)
{
    public int Delta=>After-Before;
}
public sealed record RankedRatingHistory(IReadOnlyList<RankedRatingHistoryItem> Items,long? NextBeforePlayed)
{
    public bool HasMore=>NextBeforePlayed.HasValue;
}
public sealed record RankedRatingStanding(string PolicyVersion,int Rating,long Played,string Tier,int PeakRating,long? Position,long Participants)
{
    public bool HasPosition=>Position.HasValue;
}

// Versioned, provisional four-player Elo. Scores establish order only, not magnitude.
public static class RankedRatingRules
{
    public const string Version="elo-v1";
    public const int Initial=1000,Minimum=100,Maximum=3000,K=32,PlacementMatches=10;
    public const int HistoryDefault=20,HistoryLimit=50;

    public static bool Valid(int rating)=>rating>=Minimum&&rating<=Maximum;

    public static string Tier(int rating,long played)
    {
        if(!Valid(rating)||played<0)throw new ArgumentException("Invalid rating.");
        if(played<PlacementMatches)return "provisional";
        return rating switch
        {
            <800=>"bronze",<1200=>"silver",<1600=>"gold",<2000=>"platinum",_=>"diamond"
        };
    }

    public static RankedRatingAdjustment[] Calculate(IReadOnlyList<RankedRatingInput> players)
    {
        if(players is not {Count:4}||players.Any(p=>p is null||p.Slot<1||p.Slot>4||!Valid(p.Rating)||p.Score< -48000||p.Score>72000)||
            players.Select(p=>p.Slot).Distinct().Count()!=4)
            throw new ArgumentException("Expected four rated slots with valid scores.",nameof(players));
        var ordered=players.OrderBy(p=>p.Slot).ToArray();
        return ordered.Select(player=>
        {
            double change=0;
            foreach(var opponent in ordered)
            {
                if(opponent.Slot==player.Slot)continue;
                double actual=player.Score==opponent.Score?0.5:player.Score>opponent.Score?1:0;
                double expected=1/(1+Math.Pow(10,(opponent.Rating-player.Rating)/400d));
                change+=actual-expected;
            }
            int delta=(int)Math.Round(K*change/3,MidpointRounding.AwayFromZero);
            return new RankedRatingAdjustment(player.Slot,player.Rating,Math.Clamp(player.Rating+delta,Minimum,Maximum));
        }).ToArray();
    }
}
