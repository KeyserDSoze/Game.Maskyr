using System;
using System.Collections.Generic;
using System.Linq;
using Maskyr.Art;
using Maskyr.Rules;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Editor
{
    internal static class NetworkArtAudit
    {
        private const float Tolerance=.0001f;
        [MenuItem("Maskyr/Graphics/Audit network art assets")]
        public static void Run()
        {
            var surfaces=new NetworkSurfaceLibrary();
            var prefab=NetworkCourtyardArt.GetOrCreate(surfaces);
            Validate(prefab,surfaces);
            Debug.Log("Maskyr art structure audit passed: shared collision shapes, material references and palette. Rendering not verified.");
        }

        public static void Validate(GameObject prefab,NetworkSurfaceLibrary surfaces)
        {
            if(!prefab)throw new InvalidOperationException("Missing network environment.");
            var colliders=prefab.GetComponentsInChildren<Collider>(true);
            var expected=new List<(Vector3 Center,Vector3 Size)>
            {(new Vector3(0,-.25f,0),new Vector3(24,.5f,20))};
            foreach(var o in ArenaLayout.Obstacles)
                expected.Add((new Vector3(o.X,o.Height/2,o.Z),new Vector3(o.Width,o.Height,o.Depth)));
            if(colliders.Length!=expected.Count)
                throw new InvalidOperationException("Art contains non-authoritative collider count.");
            foreach(var collider in colliders)
            {
                if(!(collider is BoxCollider box)||!box.enabled||box.isTrigger||box.GetComponent<Renderer>())
                    throw new InvalidOperationException("Expected invisible shared world BoxCollider.");
                var center=prefab.transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
                var scale=box.transform.lossyScale;
                var size=Vector3.Scale(box.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                if(Quaternion.Angle(prefab.transform.rotation,box.transform.rotation)>.01f)
                    throw new InvalidOperationException("Unexpected rotated collider.");
                int match=expected.FindIndex(e=>(e.Center-center).sqrMagnitude<Tolerance&&(e.Size-size).sqrMagnitude<Tolerance);
                if(match<0)throw new InvalidOperationException("Collider does not match shared geometry.");
                expected.RemoveAt(match);
            }
            if(expected.Count!=0)throw new InvalidOperationException("Missing shared collider.");
            var renderers=prefab.GetComponentsInChildren<MeshRenderer>(true);
            if(renderers.Length<30)throw new InvalidOperationException("Network art geometry is incomplete.");
            foreach(var renderer in renderers)
                if(!renderer.sharedMaterial||renderer.sharedMaterial.shader!=surfaces.Lit)
                    throw new InvalidOperationException("Missing or incompatible courtyard material.");
            var palette=surfaces.AvatarPalette();
            foreach(var material in new[]{palette.cloth,palette.leather,palette.linen,palette.skin,palette.metal})
                if(!material||material.shader!=surfaces.Lit)throw new InvalidOperationException("Avatar palette incompatible.");
            var smoke=surfaces.SmokeMaterial();
            if(!smoke||smoke.renderQueue<(int)RenderQueue.Transparent)
                throw new InvalidOperationException("Smoke billboard must use the transparent queue.");
            var limestone=renderers.Select(r=>r.sharedMaterial).FirstOrDefault(m=>m.name=="Limestone");
            if(!limestone||!limestone.GetTexture(surfaces.Hdrp?"_BaseColorMap":"_MainTex")||
                !limestone.GetTexture(surfaces.Hdrp?"_NormalMap":"_BumpMap")||
                !limestone.GetTexture(surfaces.Hdrp?"_MaskMap":"_OcclusionMap"))
                throw new InvalidOperationException("Surface map references missing.");
            if(prefab.GetComponentsInChildren<CourtyardAmbience>(true).Length!=3)
                throw new InvalidOperationException("Expected three ambient layers.");
        }
    }
}
