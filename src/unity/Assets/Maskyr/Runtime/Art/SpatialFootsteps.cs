using System.Collections.Generic;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Art
{
    // Bounded client-local spatial voices. Inputs are common observed motion, never hidden role.
    public sealed class SpatialFootsteps : MonoBehaviour
    {
        private const int Voices=12,Variants=4;
        private readonly AudioSource[] sources=new AudioSource[Voices];
        private readonly AudioClip[] clips=new AudioClip[Variants];
        private readonly List<Step> pending=new List<Step>(64);
        private bool initialized;
        private int variation;
        private struct Step
        {
            public Vector3 Position;
            public float Distance,Gain;
        }
        public int VoiceCapacity=>Voices;
        public void Initialize()
        {
            if(initialized)return;
            initialized=true;
            const int rate=24000;
            for(int i=0;i<Variants;i++)
            {
                var samples=FootstepSound.Generate(rate,61+i*29);
                var clip=AudioClip.Create("Original stone step "+i,samples.Length,1,rate,false);
                clip.SetData(samples,0);clips[i]=clip;
            }
            for(int i=0;i<Voices;i++)
            {
                var child=new GameObject("Spatial step voice "+i);
                child.transform.SetParent(transform,false);
                var source=child.AddComponent<AudioSource>();
                source.playOnAwake=false;source.spatialBlend=1;source.dopplerLevel=0;
                source.rolloffMode=AudioRolloffMode.Logarithmic;
                source.minDistance=1.5f;source.maxDistance=14;
                sources[i]=source;
            }
        }
        public void Request(Vector3 position,Vector3 listener,float speed)
        {
            float distance=(position-listener).sqrMagnitude;
            if(distance>196||!(speed>.05f&&speed<=10)||pending.Count>=512)return;
            pending.Add(new Step{Position=position,Distance=distance,Gain=Mathf.Lerp(.16f,.48f,Mathf.Clamp01(speed/3.2f))});
        }
        public void Flush()
        {
            if(pending.Count==0)return;
            Initialize();
            pending.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
            int index=0;
            foreach(var step in pending)
            {
                while(index<Voices&&sources[index].isPlaying)index++;
                if(index==Voices)break;
                var source=sources[index++];
                source.transform.position=step.Position;
                source.clip=clips[variation++%Variants];
                source.volume=step.Gain*PresentationAudio.Footsteps;
                source.pitch=1;source.Play();
            }
            pending.Clear();
        }
        public void Clear()
        {
            pending.Clear();
            if(initialized)foreach(var source in sources)if(source)source.Stop();
        }
        private void OnDestroy()
        {
            Clear();
            foreach(var clip in clips)if(clip)Destroy(clip);
        }
    }

    public static class PresentationAudio
    {
        public static float Ambience{get;set;}=1;
        public static float Footsteps{get;set;}=1;
    }
}
