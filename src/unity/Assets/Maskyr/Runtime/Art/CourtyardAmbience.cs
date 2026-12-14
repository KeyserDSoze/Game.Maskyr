using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Art
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class CourtyardAmbience : MonoBehaviour
    {
        [SerializeField] private int seed=173;
        [SerializeField] private SoundscapeKind kind;
        [SerializeField] private float maximumDistance=18;
        [SerializeField,Range(0,1)] private float volume=0.22f;
        private AudioClip generated;
        private float crowdGain=1;
        public SoundscapeKind Kind=>kind;
        public float TargetCrowdGain {get;private set;}=1;
        public void SetCrowdDensity(int count)
        {
            if(kind==SoundscapeKind.Market)TargetCrowdGain=MarketAmbienceRules.Gain(count);
        }
        public void ResetCrowdDensity()
        {
            TargetCrowdGain=crowdGain=1;
            if(generated)GetComponent<AudioSource>().volume=volume*PresentationAudio.Ambience;
        }
        public void Configure(SoundscapeKind value,int variation,float gain,float distance)
        {kind=value;seed=variation;volume=gain;maximumDistance=distance;}
        private void Start()=>Initialize();
        private void OnEnable(){if(generated&&Application.isPlaying)GetComponent<AudioSource>().Play();}
        private void OnDisable(){var source=GetComponent<AudioSource>();if(source)source.Stop();}
        private void Update()
        {
            if(!generated)return;
            crowdGain=MarketAmbienceRules.Approach(crowdGain,TargetCrowdGain,Time.deltaTime);
            GetComponent<AudioSource>().volume=volume*PresentationAudio.Ambience*crowdGain;
        }
        public void Initialize()
        {
            if(generated) return;
            const int rate=24000,seconds=12;
            generated=AudioClip.Create("Original synthetic courtyard "+kind,rate*seconds,1,rate,false);
            generated.SetData(SoundscapeSound.Generate(kind,rate,seconds,seed),0);
            var source=GetComponent<AudioSource>();
            source.playOnAwake=false;
            source.clip=generated; source.loop=true; source.volume=volume*PresentationAudio.Ambience*crowdGain;
            source.spatialBlend=1; source.minDistance=2; source.maxDistance=maximumDistance;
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
