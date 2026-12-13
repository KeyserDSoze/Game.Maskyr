using System.Collections;
using Maskyr.Crowd;
using Maskyr.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class CrowdPlayTests
    {
        [UnityTest] public IEnumerator PopulationBuildsAndClearsWithoutChangingPlayer()
        {
            var host = new GameObject("Crowd test");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.transform.localScale = new Vector3(40, 1, 40);
            try
            {
                var director = host.AddComponent<CrowdDirector>();
                director.enabled = false;
                director.Configure(6, 123);
                director.Build();
                Assert.AreEqual(6, director.Count);
                var npc = director.AgentAt(0);
                Assert.NotNull(npc.GetComponent<CharacterController>());
                Assert.NotNull(npc.GetComponent<PlayerMotor>());
                Assert.IsNull(npc.GetComponent<LocalInput>());
                var before = npc.transform.position;
                Physics.SyncTransforms();
                for (var i = 0; i < 10; i++) npc.Tick(0.05f);
                Assert.That(Vector3.Distance(before, npc.transform.position), Is.GreaterThan(0.05f));
                director.Clear();
                Assert.AreEqual(0, director.Count);
                yield return null;
                Assert.AreEqual(0, host.transform.childCount);
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(floor);
            }
        }
    }
}
