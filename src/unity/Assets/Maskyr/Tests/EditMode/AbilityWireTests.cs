using Maskyr.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class AbilityWireTests
    {
        [Test] public void AdditionalSkillFieldsArePrivateAndDeserialize()
        {
            var frame=JsonUtility.FromJson<SnapshotMessage>("{\"version\":1,\"self\":{\"skills\":{\"blinkCooldownMs\":18000,\"revealedEntityId\":42,\"silenced\":true,\"poisoned\":false}}}");
            Assert.AreEqual(42,frame.self.skills.revealedEntityId);
            Assert.AreEqual(18000,frame.self.skills.blinkCooldownMs);
            Assert.IsTrue(frame.self.skills.silenced);
            StringAssert.Contains("\"ability\":8",JsonUtility.ToJson(new InputMessage{sequence=2,ability=8}));
        }

        [Test] public void StarterIntentAndCooldownsUseCompatibleWireFields()
        {
            var input=JsonUtility.ToJson(new InputMessage{sequence=8,ability=2});
            StringAssert.Contains("\"ability\":2",input);
            var frame=JsonUtility.FromJson<SnapshotMessage>("{\"version\":1,\"map\":\"hollow-courtyard-v1\",\"smoke\":[{\"effectId\":4,\"x\":0,\"z\":1,\"radius\":3,\"endsAtMs\":3000}],\"self\":{\"disguiseCooldownMs\":15000,\"smokeCooldownMs\":10000}}");
            Assert.AreEqual("hollow-courtyard-v1",frame.map);
            Assert.AreEqual(4,frame.smoke[0].effectId);
            Assert.AreEqual(10000,frame.self.smokeCooldownMs);
        }
    }
}
