namespace Game.Maskyr.Domains.Progression;

public enum MatchOutcome { Victory, Defeat }
public enum UnlockKind { Character, Skill }

public sealed record UnlockDefinition(string Id, UnlockKind Kind, int RequiredLevel);

public sealed record ProgressionSnapshot(string PolicyVersion, long TotalXp, int Level, long CurrentLevelXp,
    long? NextLevelXp, IReadOnlyList<string> UnlockedCharacters, IReadOnlyList<string> UnlockedSkills);

public sealed record ProgressionChange(int AwardedXp, ProgressionSnapshot Before, ProgressionSnapshot After);

public sealed class ProgressionPolicy
{
    private readonly long[] _thresholds;
    private readonly UnlockDefinition[] _unlocks;
    private readonly int _victoryXp;
    private readonly int _defeatXp;

    public ProgressionPolicy(string version, int victoryXp, int defeatXp,
        IEnumerable<long> thresholds, IEnumerable<UnlockDefinition> unlocks)
    {
        if (string.IsNullOrWhiteSpace(version) || victoryXp <= defeatXp || defeatXp <= 0)
            throw new ArgumentException("Version and positive rewards with victory greater than defeat are required.");

        _thresholds = thresholds.ToArray();
        _unlocks = unlocks.ToArray();
        if (_thresholds.Length == 0 || _thresholds[0] != 0)
            throw new ArgumentException("Level one must begin at zero XP.", nameof(thresholds));

        for (var i = 1; i < _thresholds.Length; i++)
            if (_thresholds[i] <= _thresholds[i - 1])
                throw new ArgumentException("XP thresholds must be strictly increasing.", nameof(thresholds));

        if (_unlocks.Any(u => u is null || string.IsNullOrWhiteSpace(u.Id) ||
                u.Id.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')) ||
                !Enum.IsDefined(u.Kind) || u.RequiredLevel < 1 || u.RequiredLevel > _thresholds.Length) ||
            _unlocks.Select(u => (u.Kind, u.Id)).Distinct().Count() != _unlocks.Length ||
            !Enum.GetValues<UnlockKind>().All(kind => _unlocks.Any(u => u.Kind == kind && u.RequiredLevel == 1)))
            throw new ArgumentException("Invalid unlock catalog; unique IDs, valid levels and starter content are required.", nameof(unlocks));

        Version = version;
        _victoryXp = victoryXp;
        _defeatXp = defeatXp;
    }

    public string Version { get; }

    // The level at which each character in the catalog becomes available.
    public IReadOnlyDictionary<string,int> CharacterLevels =>
        _unlocks.Where(u=>u.Kind==UnlockKind.Character).ToDictionary(u=>u.Id,u=>u.RequiredLevel,StringComparer.Ordinal);

    public bool Contains(UnlockKind kind,string id)=>_unlocks.Any(u=>u.Kind==kind&&string.Equals(u.Id,id,StringComparison.Ordinal));

    public int GetReward(MatchOutcome outcome) => outcome switch
    {
        MatchOutcome.Victory => _victoryXp,
        MatchOutcome.Defeat => _defeatXp,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    public ProgressionSnapshot Evaluate(long totalXp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalXp);
        var index = Array.BinarySearch(_thresholds, totalXp);
        if (index < 0)
            index = ~index - 1;

        var level = index + 1;
        return new ProgressionSnapshot(Version, totalXp, level, _thresholds[index],
            level == _thresholds.Length ? null : _thresholds[index + 1],
            Unlocked(UnlockKind.Character, level), Unlocked(UnlockKind.Skill, level));
    }

    public ProgressionChange Award(long totalXp, MatchOutcome outcome)
    {
        var before = Evaluate(totalXp);
        var reward = GetReward(outcome);
        return new ProgressionChange(reward, before, Evaluate(checked(totalXp + reward)));
    }

    private IReadOnlyList<string> Unlocked(UnlockKind kind, int level) =>
        Array.AsReadOnly(_unlocks.Where(u => u.Kind == kind && u.RequiredLevel <= level).Select(u => u.Id).ToArray());
}
