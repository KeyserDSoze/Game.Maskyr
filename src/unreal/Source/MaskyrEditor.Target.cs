using UnrealBuildTool;

public class MaskyrEditorTarget:TargetRules
{
    public MaskyrEditorTarget(TargetInfo Target):base(Target)
    {
        Type=TargetType.Editor;
        DefaultBuildSettings=BuildSettingsVersion.Latest;
        IncludeOrderVersion=EngineIncludeOrderVersion.Latest;
        ExtraModuleNames.Add("Maskyr");
    }
}
