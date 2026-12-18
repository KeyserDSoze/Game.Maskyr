using System.Collections;
using Maskyr.Art;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class SmokeCloudTests
    {
        [UnityTest] public IEnumerator SmokeParticlesHaveBoundedCountAndNoCollider()
        {
            var root=new GameObject("Smoke test");
            var cloud=root.AddComponent<SmokeCloud>();
            cloud.Configure(null,3,7);
            var particles=root.GetComponent<ParticleSystem>();
            Assert.AreEqual(SmokeCloud.MaximumParticles,particles.main.maxParticles);
            Assert.AreEqual(7u,particles.randomSeed);
            Assert.AreEqual(0,root.GetComponentsInChildren<Collider>().Length);
            yield return null;
            Assert.LessOrEqual(particles.particleCount,SmokeCloud.MaximumParticles);
            Object.Destroy(root);yield return null;
        }
    }
}
