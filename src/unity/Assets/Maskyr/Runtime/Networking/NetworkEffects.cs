using System.Collections.Generic;
using Maskyr.Rules;
using Maskyr.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Networking
{
    // Ownerless smoke visualization. Collision/visibility remains server-owned.
    public sealed class NetworkEffects : MonoBehaviour
    {
        private readonly Dictionary<int,GameObject> effects=new();
        private Material material;
        private GameObject environment,courtyardArt,flatFloor;
        private bool ownsMaterial;
        private string currentMap;
        private CourtyardAmbience[] ambience=System.Array.Empty<CourtyardAmbience>();
        public void Configure(GameObject art,GameObject flat,Material smokeMaterial)
        {courtyardArt=art;flatFloor=flat;material=smokeMaterial;currentMap=null;}
        public void SetMap(string map)
        {
            if(map==currentMap)return;
            ResetCrowdAmbience();
            ambience=System.Array.Empty<CourtyardAmbience>();
            if(environment){environment.SetActive(false);Destroy(environment);}
            currentMap=map;
            environment=null;
            bool courtyard=map==ArenaLayout.Courtyard;
            if(flatFloor)flatFloor.SetActive(!courtyard||!courtyardArt);
            if(courtyardArt)courtyardArt.SetActive(courtyard);
            else if(courtyard)environment=CourtyardBlockout.Build(transform,true);
            if(courtyard)
            {
                var root=courtyardArt?courtyardArt:environment;
                if(root)ambience=root.GetComponentsInChildren<CourtyardAmbience>(true);
            }
        }
        public void ApplyCrowdAmbience(EntityMessage[] entities,bool running)
        {
            if(!running||entities==null){ResetCrowdAmbience();return;}
            foreach(var source in ambience)
            {
                if(!source||source.Kind!=SoundscapeKind.Market)continue;
                var position=source.transform.position;
                var anchor=new ArenaPoint(position.x,position.z);
                int nearby=0;
                foreach(var entity in entities)
                    if(entity!=null&&MarketAmbienceRules.Near(anchor,new ArenaPoint(entity.x,entity.z),entity.visible))nearby++;
                source.SetCrowdDensity(nearby);
            }
        }
        public void ResetCrowdAmbience()
        {
            foreach(var source in ambience)if(source)source.ResetCrowdDensity();
        }
        public void Apply(SmokeMessage[] smoke)
        {
            var seen=new HashSet<int>();
            if(smoke!=null)
                foreach(var effect in smoke)
                {
                    if(effect==null||effect.effectId<=0||!seen.Add(effect.effectId)||
                        !(effect.radius>0&&effect.radius<=3)||float.IsNaN(effect.x)||float.IsInfinity(effect.x)||
                        float.IsNaN(effect.z)||float.IsInfinity(effect.z))continue;
                    if(!effects.TryGetValue(effect.effectId,out var item))
                    {
                        if(!material)
                        {
                            var pipeline=GraphicsSettings.currentRenderPipeline;
                            var shader=Shader.Find(pipeline&&pipeline.GetType().Name.Contains("HDRenderPipeline")?"HDRP/Lit":"Standard");
                            if(shader)
                            {
                                material=new Material(shader){name="Smoke volume preview"};ownsMaterial=true;
                                if(material.HasProperty("_Color"))material.SetColor("_Color",new Color(.44f,.44f,.44f));
                                if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",new Color(.44f,.44f,.44f));
                            }
                        }
                        if(material&&material.renderQueue>=3000)
                        {
                            item=new GameObject("Smoke particles");
                            item.transform.SetParent(transform,false);
                            item.AddComponent<SmokeCloud>().Configure(material,effect.radius,effect.effectId);
                        }
                        else
                        {
                            // Existing legacy scenes may still reference the old opaque placeholder.
                            item=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            item.name="Smoke volume preview";item.transform.SetParent(transform,false);
                            var collider=item.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
                            if(material)item.GetComponent<Renderer>().sharedMaterial=material;
                        }
                        effects.Add(effect.effectId,item);
                    }
                    item.transform.position=new Vector3(effect.x,1,effect.z);
                    if(!item.GetComponent<SmokeCloud>())item.transform.localScale=new Vector3(effect.radius*2,2.4f,effect.radius*2);
                }
            var removed=new List<int>();
            foreach(var pair in effects)if(!seen.Contains(pair.Key)){pair.Value.SetActive(false);Destroy(pair.Value);removed.Add(pair.Key);}
            foreach(int id in removed)effects.Remove(id);
        }
        public void Clear(){Apply(null);ResetCrowdAmbience();SetMap(ArenaLayout.Flat);}
        private void OnDestroy(){if(ownsMaterial&&material)Destroy(material);}
    }
}
