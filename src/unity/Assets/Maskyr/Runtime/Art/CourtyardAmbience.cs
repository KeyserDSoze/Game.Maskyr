using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Art
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class CourtyardAmbience : MonoBehaviour
    {
        [SerializeField] private int seed=173;
        [SerializeField,Range(0,1)] private float volume=0.22f;
        private AudioClip generated;
        private void Start()=>Initialize();
        public void Initialize()
        {
            if(generated) return;
            const int rate=24000,seconds=12;
            generated=AudioClip.Create("Original synthetic courtyard water",rate*seconds,1,rate,false);
            generated.SetData(AmbientLoop.Generate(rate,seconds,seed),0);
            var source=GetComponent<AudioSource>();
            source.playOnAwake=false;
            source.clip=generated; source.loop=true; source.volume=volume;
            source.spatialBlend=1; source.minDistance=2; source.maxDistance=18;
            source.rolloffMode=AudioRolloffMode.Logarithmic;
            if(Application.isPlaying) source.Play();
        }
        public void Release()
        {
            if(!generated) return;
            var source=GetComponent<AudioSource>();
            if(source) { source.Stop(); source.clip=null; }
            if(Application.isPlaying) Destroy(generated); else DestroyImmediate(generated);
            generated=null;
        }
        private void OnDestroy()=>Release();
    }
}
