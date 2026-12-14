namespace Game.Maskyr.Domains.Matchmaking;

public sealed record PracticeScore(int Slot,int Score);
public sealed record PracticeResult(int Slot,int Score,string Outcome);

public static class PracticeResultRules
{
    // Bounded by the current 480-second session and one-second strike cooldown.
    public static PracticeResult[] Resolve(IReadOnlyList<PracticeScore> scores)
    {
        if(scores is null||scores.Count!=4||scores.Any(s=>s is null||s.Slot<1||s.Slot>4||
            s.Score< -48000||s.Score>72000)||scores.Select(s=>s.Slot).Distinct().Count()!=4)
            throw new ArgumentException("Expected four unique practice slots with bounded scores.",nameof(scores));
        int max=scores.Max(s=>s.Score);
        bool draw=scores.Count(s=>s.Score==max)>1;
        return scores.OrderBy(s=>s.Slot).Select(s=>new PracticeResult(s.Slot,s.Score,
            s.Score!=max?"Defeat":draw?"Draw":"Victory")).ToArray();
    }
}
