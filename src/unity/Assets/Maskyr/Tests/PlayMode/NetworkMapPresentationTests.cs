using System.Collections;
using Maskyr.Networking;
using Maskyr.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class NetworkMapPresentationTests
    {
        [UnityTest] public IEnumerator MapSwitchActivatesOnlyTheSelectedEnvironment()
        {
            var root=new GameObject("Map presentation");
            var flat=new GameObject("Flat");flat.transform.SetParent(root.transform);
            var courtyard=new GameObject("Courtyard");courtyard.transform.SetParent(root.transform);
            var effects=root.AddComponent<NetworkEffects>();
            effects.Configure(courtyard,flat,null);
            effects.SetMap(ArenaLayout.Flat);
            Assert.IsTrue(flat.activeSelf);Assert.IsFalse(courtyard.activeSelf);
            effects.SetMap(ArenaLayout.Courtyard);
            Assert.IsFalse(flat.activeSelf);Assert.IsTrue(courtyard.activeSelf);
            effects.Clear();
            Assert.IsTrue(flat.activeSelf);Assert.IsFalse(courtyard.activeSelf);
            Object.Destroy(root);yield return null;
        }
    }
}
