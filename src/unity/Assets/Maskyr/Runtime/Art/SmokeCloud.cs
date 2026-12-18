using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Art
{
    // Bounded presentation only. The server owns smoke position, radius and lifetime.
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class SmokeCloud : MonoBehaviour
    {
        public const int MaximumParticles=48;
        public void Configure(Material material,float radius,int effectId)
        {
            var particles=GetComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed=false;
            particles.randomSeed=(uint)Mathf.Max(1,effectId);
            var main=particles.main;
            main.playOnAwake=false;main.loop=true;main.duration=1.5f;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.9f,1.5f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.08f,.22f);
            main.startSize=new ParticleSystem.MinMaxCurve(radius*.42f,radius*.74f);
            main.maxParticles=MaximumParticles;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var shape=particles.shape;
            shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Sphere;
            shape.radius=radius*.57f;
            var emission=particles.emission;emission.enabled=true;emission.rateOverTime=28;
            var renderer=GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            particles.Simulate(.65f,true,true,true);
            particles.Play();
        }
    }
}
