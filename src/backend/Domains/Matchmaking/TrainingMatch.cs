namespace Game.Maskyr.Domains.Matchmaking;

// A finished match against the computer, as the training server saw it. It never carries XP.
public sealed record TrainingMatch(Guid MatchId, string Mode, string Difficulty, string Character, int Score,
    int Placement, string Outcome, int Targets, int Mistakes, int Falls)
{
    private const int MaximumCount = 14400;

    public bool IsValid =>
        MatchId != Guid.Empty &&
        (Mode=="contract" || PracticeModes.Supports(Mode)) &&
        Difficulty is "beginner" or "standard" or "expert" &&
        Character is "noble" or "alchemist" or "mercenary" or "phantom" or "merchant" or "scholar" or "artisan" or "pilgrim" &&
        Score is >= -48000 and <= 72000 &&
        Placement is >= 1 and <= 4 &&
        (Outcome is "Victory" or "Draw" ? Placement == 1 : Outcome == "Defeat" && Placement > 1) &&
        Targets is >= 0 and <= MaximumCount && Mistakes is >= 0 and <= MaximumCount && Falls is >= 0 and <= MaximumCount;
}

public sealed record TrainingDetail(string Difficulty, string Character, int Placement, int Targets, int Mistakes, int Falls);
