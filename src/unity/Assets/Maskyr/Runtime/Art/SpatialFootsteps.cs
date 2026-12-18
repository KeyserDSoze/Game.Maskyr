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
        private readonly FootstepBudget pending=new FootstepBudget(Voices);
        private bool initialized;
        private int variation;
        public int VoiceCapacity=>Voices;
        public int PendingCount=>pending.Count;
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
        public void Request(Vector3 position,Vector3 listener,float speed,int entityId=0)
        {
            float distance=(position-listener).sqrMagnitude;
            pending.Add(new FootstepRequest(entityId,new ArenaPoint(position.x,position.z),distance,speed,position.y));
        }
        public void Flush()
        {
            if(pending.Count==0)return;
            Initialize();
            int index=0;
            for(int i=0;i<pending.Count;i++)
            {
                while(index<Voices&&sources[index].isPlaying)index++;
                if(index==Voices)break;
                var step=pending.At(i);
                var source=sources[index++];
                source.transform.position=new Vector3(step.Position.X,step.Y,step.Position.Z);
                source.clip=clips[variation];
                variation=(variation+1)%Variants;
                source.volume=Mathf.Lerp(.16f,.48f,Mathf.Clamp01(step.Speed/3.2f))*PresentationAudio.Footsteps;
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
