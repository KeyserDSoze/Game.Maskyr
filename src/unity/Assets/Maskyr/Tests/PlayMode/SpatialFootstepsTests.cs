using System.Collections;
using Maskyr.Art;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class SpatialFootstepsTests
    {
        [UnityTest] public IEnumerator VoicePoolIsBoundedIndependentOfActorCount()
        {
            var root=new GameObject("Step pool");
            var pool=root.AddComponent<SpatialFootsteps>();
            pool.Initialize();pool.Initialize();
            Assert.AreEqual(12,root.GetComponentsInChildren<AudioSource>().Length);
            for(int i=0;i<300;i++)pool.Request(Vector3.zero,Vector3.zero,1.5f);
            pool.Flush();
            Assert.AreEqual(pool.VoiceCapacity,root.GetComponentsInChildren<AudioSource>().Length);
            pool.Clear();
            Object.Destroy(root);yield return null;
        }
    }
}
