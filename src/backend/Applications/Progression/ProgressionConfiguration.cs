using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Applications.Progression;

internal static class ProgressionConfiguration
{
    public static ProgressionPolicy Load(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection("Progression");
        var version = section["Version"] ?? throw new InvalidOperationException("Progression version is missing.");
        var thresholds = section.GetSection("Thresholds").Get<long[]>() ?? [];
        var unlocks = section.GetSection("Unlocks").GetChildren().Select(item => new UnlockDefinition(
            item["Id"] ?? throw new InvalidOperationException("Unlock ID is missing."),
            Enum.Parse<UnlockKind>(item["Kind"] ?? throw new InvalidOperationException("Unlock kind is missing.")),
            item.GetValue<int>("RequiredLevel"))).ToArray();
        return new ProgressionPolicy(version, section.GetValue<int>("VictoryXp"), section.GetValue<int>("DefeatXp"),
            thresholds, unlocks);
    }
}
