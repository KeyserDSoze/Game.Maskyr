namespace Game.Maskyr.Domains.Progression;

public sealed record LoadoutSelection(string CharacterId,string[] Skills);

public static class LoadoutRules
{
    public const int Slots=2;
    public static bool IsAllowed(ProgressionPolicy policy,ProgressionSnapshot snapshot,LoadoutSelection? value)=>
        value is not null&&value.CharacterId is {Length:>0 and <=128}&&
        policy.Contains(UnlockKind.Character,value.CharacterId)&&
        snapshot.UnlockedCharacters.Contains(value.CharacterId,StringComparer.Ordinal)&&
        value.Skills is {Length:>=1 and <=Slots}&&
        value.Skills.Distinct(StringComparer.Ordinal).Count()==value.Skills.Length&&
        value.Skills.All(id=>id is {Length:>0 and <=128}&&policy.Contains(UnlockKind.Skill,id)&&
            snapshot.UnlockedSkills.Contains(id,StringComparer.Ordinal));

    public static LoadoutSelection Default(ProgressionPolicy policy,ProgressionSnapshot snapshot)
    {
        var starter=policy.Evaluate(0);
        var selected=new LoadoutSelection(starter.UnlockedCharacters.First(),
            starter.UnlockedSkills.Take(Slots).ToArray());
        if(!IsAllowed(policy,snapshot,selected))throw new InvalidOperationException("No valid starter loadout.");
        return selected;
    }
}
