using System.Collections;
using System.Linq;
using Maskyr.Art;
using Maskyr.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class AvatarPresentationTests
    {
        [UnityTest]
        public IEnumerator SharedAppearanceDoesNotDependOnActorRoleOrChangeCollision()
        {
            var player=MakeActor("Player");
            var civilian=MakeActor("Civilian");
            try
            {
                player.AddComponent<LocalInput>().enabled=false;
                PlaceholderAvatar.AddTo(player);
                PlaceholderAvatar.AddTo(civilian);
                PlaceholderAvatar.SetAppearance(player,2);
                PlaceholderAvatar.SetAppearance(civilian,2);
                // Start constructs the visual; Destroy removes its disabled primitive colliders at end of frame.
                yield return null;
                yield return null;
                var a=player.GetComponent<AvatarPresentation>();
                var b=civilian.GetComponent<AvatarPresentation>();
                Assert.AreEqual("mercenary",a.ArchetypeId);
                Assert.AreEqual(a.ArchetypeId,b.ArchetypeId);
                CollectionAssert.AreEqual(
                    player.GetComponentsInChildren<Renderer>().Select(x=>x.name).ToArray(),
                    civilian.GetComponentsInChildren<Renderer>().Select(x=>x.name).ToArray());
                Assert.Greater(player.GetComponentsInChildren<Renderer>().Length,8);
                Assert.AreEqual(2,player.GetComponentInChildren<LODGroup>().GetLODs().Length);
                Assert.AreEqual(2,civilian.GetComponentInChildren<LODGroup>().GetLODs().Length);
                Assert.AreEqual(2,player.GetComponentsInChildren<Transform>().Count(t=>t.name=="Knee"));
                Assert.AreEqual(2,civilian.GetComponentsInChildren<Transform>().Count(t=>t.name=="Elbow"));
                Assert.AreEqual(1,player.GetComponentsInChildren<Collider>().Length);
                Assert.AreEqual(1,civilian.GetComponentsInChildren<Collider>().Length);
                Assert.AreEqual(2f,player.GetComponent<CharacterController>().height);
                Assert.AreEqual(0.4f,player.GetComponent<CharacterController>().radius);
                var count=player.GetComponentsInChildren<Renderer>().Length;
                PlaceholderAvatar.SetAppearance(player,2);
                Assert.AreEqual(count,player.GetComponentsInChildren<Renderer>().Length);
                var life=player.AddComponent<PracticeActor>();
                life.Initialize(1);
                life.SetHidden();
                Assert.IsTrue(player.GetComponentsInChildren<Renderer>().All(x=>!x.enabled));
                life.Respawn(Vector3.one);
                Assert.IsTrue(player.GetComponentsInChildren<Renderer>().All(x=>x.enabled));
            }
            finally { Object.Destroy(player); Object.Destroy(civilian); }
        }

        private static GameObject MakeActor(string name)
        {
            var actor=new GameObject(name);
            var controller=actor.AddComponent<CharacterController>();
            controller.height=2;controller.radius=0.4f;
            actor.AddComponent<PlayerMotor>();
            return actor;
        }
    }
}
