using System.Collections;
using Maskyr.Art;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class AmbientTests
    {
        [UnityTest] public IEnumerator AmbientSourceUsesSpatialLoopAndCleansUp()
        {
            var actor=new GameObject("Ambient test");
            try
            {
                var ambience=actor.AddComponent<CourtyardAmbience>();
                ambience.Initialize();
                var source=actor.GetComponent<AudioSource>();
                Assert.NotNull(source.clip);
                Assert.IsTrue(source.loop);
                Assert.AreEqual(1f,source.spatialBlend);
                Assert.Greater(source.maxDistance,source.minDistance);
                ambience.Release();
                Assert.IsNull(source.clip);
                yield return null;
            }
            finally { Object.Destroy(actor); }
        }

        [UnityTest] public IEnumerator MarketDensityResetsWithoutChangingWaterOrCreatingSources()
        {
            var root=new GameObject("Market ambience test");
            var water=new GameObject("Water ambience test");
            try
            {
                var market=root.AddComponent<CourtyardAmbience>();
                market.Configure(Maskyr.Rules.SoundscapeKind.Market,293,.19f,16);
                var other=water.AddComponent<CourtyardAmbience>();
                market.Initialize();other.Initialize();
                market.SetCrowdDensity(0);other.SetCrowdDensity(0);
                Assert.AreEqual(.35f,market.TargetCrowdGain,.0001f);
                Assert.AreEqual(1f,other.TargetCrowdGain);
                market.SetCrowdDensity(300);
                Assert.AreEqual(1f,market.TargetCrowdGain);
                market.SetCrowdDensity(0);market.ResetCrowdDensity();
                Assert.AreEqual(1f,market.TargetCrowdGain);
                Assert.AreEqual(1,root.GetComponents<AudioSource>().Length);
            }
            finally{Object.Destroy(root);Object.Destroy(water);}
            yield return null;
        }

    }
}
