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
    }
}
