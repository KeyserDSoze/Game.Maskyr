using Maskyr.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class ProfileWireTests
    {
        [Test] public void MatchHistoryWireDistinguishesZeroScoreFromMissingScore()
        {
            var page=JsonUtility.FromJson<MatchHistoryMessage>("{\"items\":[{\"mode\":\"wanted\",\"state\":\"completed\",\"hasScore\":true,\"score\":0,\"outcome\":\"Draw\",\"awardedXp\":0},{\"mode\":\"deathmatch\",\"state\":\"aborted\",\"hasScore\":false,\"awardedXp\":0}]}");
            Assert.AreEqual(2,page.items.Length);
            Assert.IsTrue(page.items[0].hasScore);
            Assert.AreEqual(0,page.items[0].score);
            Assert.IsFalse(page.items[1].hasScore);
        }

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
