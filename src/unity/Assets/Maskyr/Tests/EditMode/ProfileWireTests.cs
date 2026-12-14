using Maskyr.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class ProfileWireTests
    {
        [Test] public void ProfileAndSavedSelectionMatchApiFields()
        {
            var profile=JsonUtility.FromJson<ProgressionMessage>("{\"level\":1,\"totalXp\":40,\"unlockedCharacters\":[\"noble\"],\"unlockedSkills\":[\"disguise\",\"smoke\"]}");
            var selected=JsonUtility.FromJson<LoadoutMessage>("{\"characterId\":\"noble\",\"skills\":[\"smoke\"]}");
            var panel=new ProfilePanel(profile,selected);
            Assert.AreEqual(40,profile.totalXp);
            Assert.AreEqual("noble",panel.Selection.characterId);
            CollectionAssert.AreEqual(new[]{"smoke"},panel.Selection.skills);
            Assert.IsFalse(panel.Confirmed);
        }
    }
}
