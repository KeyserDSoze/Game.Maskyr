using UnrealBuildTool;

public class Maskyr:ModuleRules
{
    public Maskyr(ReadOnlyTargetRules Target):base(Target)
    {
        PCHUsage=PCHUsageMode.UseExplicitOrSharedPCHs;
        PublicDependencyModuleNames.AddRange(new[]{"Core","CoreUObject","Engine"});
        PrivateDependencyModuleNames.AddRange(new[]{"PhysicsCore","HTTP","WebSockets","Json","JsonUtilities","InputCore","NavigationSystem","ApplicationCore","Slate","SlateCore"});
    }
}
