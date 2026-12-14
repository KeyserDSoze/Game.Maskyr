using UnrealBuildTool;

// Experimental source-engine embedding target; not the ordinary Server EXE.
public class MaskyrLibraryTarget:TargetRules
{
    public MaskyrLibraryTarget(TargetInfo Target):base(Target)
    {
        if(Target.Platform!=UnrealTargetPlatform.Win64)
            throw new BuildException("Maskyr embedded library requires Win64.");
        Type=TargetType.Game;
        DefaultBuildSettings=BuildSettingsVersion.Latest;
        IncludeOrderVersion=EngineIncludeOrderVersion.Latest;
        LinkType=TargetLinkType.Monolithic;
        bShouldCompileAsDLL=true;
        GlobalDefinitions.Add("UE_LIBRARY_ENABLED=1");
        ExtraModuleNames.AddRange(new[]{"Maskyr","UELibrary"});
    }
}
