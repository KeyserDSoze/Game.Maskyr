using UnrealBuildTool;

public class MaskyrServerTarget:TargetRules
{
    public MaskyrServerTarget(TargetInfo Target):base(Target)
    {
        Type=TargetType.Server;
        DefaultBuildSettings=BuildSettingsVersion.Latest;
        IncludeOrderVersion=EngineIncludeOrderVersion.Latest;
        ExtraModuleNames.Add("Maskyr");
    }
}
