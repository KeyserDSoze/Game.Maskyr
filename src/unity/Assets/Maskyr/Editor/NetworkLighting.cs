using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Maskyr.Editor
{
    internal static class NetworkLighting
    {
        // Explicit opt-in; use a Wizard-created asset with configured project resources.
        [MenuItem("Maskyr/Graphics/Apply selected configured HDRP asset")]
        public static void ApplySelected()
        {
            if(!(Selection.activeObject is HDRenderPipelineAsset asset))
                throw new InvalidOperationException("Select the HDRP asset created by the HDRP Wizard.");
            if(PlayerSettings.colorSpace!=ColorSpace.Linear)
                throw new InvalidOperationException("Finish HDRP Wizard setup (Linear color space required).");
            if(!EditorUtility.DisplayDialog("Maskyr HDRP","Assign the selected asset to Graphics and the current quality level? Other quality overrides and existing scene materials are not migrated.","Apply","Cancel"))
                return;
            GraphicsSettings.defaultRenderPipeline=asset;
            QualitySettings.renderPipeline=asset;
            AssetDatabase.SaveAssets();
            Debug.Log("HDRP assigned. Check HDRP Wizard project/global resources and all other quality levels before building.");
        }

        public static void Setup(NetworkSurfaceLibrary surfaces,Camera camera,Light sun)
        {
            sun.color=new Color(1,.83f,.65f);
            sun.shadows=LightShadows.Soft;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.58f,.66f,.78f);
            RenderSettings.ambientEquatorColor=new Color(.37f,.34f,.31f);
            RenderSettings.ambientGroundColor=new Color(.19f,.17f,.15f);
            if(!surfaces.Hdrp)
            {
                sun.intensity=1.15f;
                RenderSettings.fog=true;
                RenderSettings.fogColor=new Color(.65f,.67f,.66f);
                RenderSettings.fogMode=FogMode.ExponentialSquared;
                RenderSettings.fogDensity=.008f;
                return;
            }
            if(PlayerSettings.colorSpace!=ColorSpace.Linear)
                throw new InvalidOperationException("HDRP requires Linear color space. Run HDRP Wizard first.");
            if(!camera.GetComponent<HDAdditionalCameraData>())camera.gameObject.AddComponent<HDAdditionalCameraData>();
            if(!sun.GetComponent<HDAdditionalLightData>())sun.gameObject.AddComponent<HDAdditionalLightData>();
            sun.lightUnit=LightUnit.Lux;sun.intensity=20000;
            RenderSettings.fog=false;
            string path=surfaces.Folder+"/CourtyardLighting.asset";
            var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile,path);
                var environment=profile.Add<VisualEnvironment>(true);
                environment.skyType.Override((int)SkyType.Gradient);
                var sky=profile.Add<GradientSky>(true);
                sky.top.Override(new Color(.29f,.48f,.78f));
                sky.middle.Override(new Color(.72f,.76f,.79f));
                sky.bottom.Override(new Color(.35f,.31f,.27f));
                var exposure=profile.Add<Exposure>(true);
                exposure.mode.Override(ExposureMode.Fixed);
                exposure.fixedExposure.Override(12f);
                var tone=profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                // Mild distance haze. Do not mask nearby actor silhouettes.
                var fog=profile.Add<Fog>(false);
                fog.enabled.Override(true);
                fog.meanFreePath.Override(140f);
                foreach(var component in profile.components)
                    if(!AssetDatabase.Contains(component))AssetDatabase.AddObjectToAsset(component,profile);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }
            var volume=new GameObject("Courtyard global lighting").AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=10;volume.sharedProfile=profile;
        }
    }
}
