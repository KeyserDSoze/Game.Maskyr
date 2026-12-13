using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Maskyr.Gameplay;

namespace Maskyr.Tests {
 public class MotorTests {
  [UnityTest] public IEnumerator MotorMovesAndStops() {
   var actor = new GameObject("Test actor");
   try {
    actor.AddComponent<CharacterController>();
    var motor = actor.AddComponent<PlayerMotor>();
    motor.Step(Vector2.up,Vector3.forward,0.1f);
    Assert.That(actor.transform.position.z, Is.GreaterThan(0));
    var z = actor.transform.position.z;
    motor.Step(Vector2.zero,Vector3.forward,0.1f);
    Assert.That(actor.transform.position.z,Is.EqualTo(z).Within(0.001));
    yield return null;
   } finally { Object.Destroy(actor); }
  }
 }
}
