using System.Collections;
using Maskyr.Gameplay;
using Maskyr.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class DeathmatchSceneTests
    {
        [UnityTest]
        public IEnumerator GeometryRequiresFacingRangeAndClearLine()
        {
            var a = Actor(Vector3.zero);
            var b = Actor(new Vector3(0,0,1.8f));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0,0,10);
            try
            {
                Physics.SyncTransforms();
                Assert.IsTrue(StrikeGeometry.Observe(a.transform,b.transform,1).Visible);
                Assert.That(StrikeGeometry.Observe(a.transform,b.transform,1).Alignment, Is.GreaterThan(0.9f));
                wall.transform.position = new Vector3(0,0,0.9f);
                wall.transform.localScale = new Vector3(2,2,0.2f);
                Physics.SyncTransforms();
                Assert.IsFalse(StrikeGeometry.Observe(a.transform,b.transform,1).Visible);
                yield return null;
            }
            finally { Object.Destroy(a); Object.Destroy(b); Object.Destroy(wall); }
        }

        [UnityTest]
        public IEnumerator AvatarLifeDisablesCollisionAndRestoresPosition()
        {
            var actor = Actor(Vector3.zero);
            try
            {
                var life = actor.AddComponent<PracticeActor>();
                life.Initialize(1);
                life.SetHidden();
                Assert.IsFalse(actor.GetComponent<CharacterController>().enabled);
                Assert.IsFalse(life.Visible);
                life.Respawn(new Vector3(2,1,3));
                Assert.IsTrue(life.Visible);
                Assert.IsTrue(actor.GetComponent<CharacterController>().enabled);
                Assert.AreEqual(new Vector3(2,1,3), actor.transform.position);
                yield return null;
            }
            finally { Object.Destroy(actor); }
        }

        private static GameObject Actor(Vector3 position)
        {
            var actor = new GameObject("Test actor");
            actor.transform.position = position;
            var controller = actor.AddComponent<CharacterController>();
            controller.height = 2;
            controller.radius = 0.4f;
            actor.AddComponent<PlayerMotor>();
            PlaceholderAvatar.AddTo(actor);
            return actor;
        }
    }
}
