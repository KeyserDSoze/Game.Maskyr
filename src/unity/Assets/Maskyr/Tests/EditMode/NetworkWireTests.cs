using Maskyr.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class NetworkWireTests
    {
        [Test] public void SnapshotJsonMatchesWireNames()
        {
            const string json="{\"version\":1,\"state\":\"running\",\"tick\":3,\"remainingMs\":479900,\"entities\":[{\"entityId\":9,\"appearance\":2,\"x\":1,\"z\":2,\"facingX\":0,\"facingZ\":1,\"speed\":1.6,\"visible\":true}],\"self\":{\"entityId\":9,\"targetAppearance\":1,\"score\":100,\"acknowledgedSequence\":4,\"x\":1,\"z\":2,\"alive\":true}}";
            var frame=JsonUtility.FromJson<SnapshotMessage>(json);
            Assert.AreEqual(1,frame.version);
            Assert.AreEqual(3,frame.tick);
            Assert.AreEqual(9,frame.self.entityId);
            Assert.AreEqual(2,frame.entities[0].appearance);
            Assert.IsTrue(frame.entities[0].visible);
        }
        [Test] public void InputWireCannotSupplyActorOrPositionOrScore()
        {
            var json=JsonUtility.ToJson(new InputMessage{version=1,sequence=8,x=0,z=1,strike=true});
            StringAssert.Contains("\"sequence\":8",json);
            StringAssert.DoesNotContain("playerId",json);
            StringAssert.DoesNotContain("target",json);
            StringAssert.DoesNotContain("score",json);
        }
    }
}
