using NUnit.Framework;
using UnityEngine;
using Maskyr.Gameplay;

namespace Maskyr.Tests {
 public class MovementTests {
  [TestCase(1,1)] [TestCase(-1,1)] public void DiagonalDoesNotIncreaseSpeed(float x,float y) {
   Assert.That(MovementMath.PlanarVelocity(new Vector2(x,y), Vector3.forward, 3).magnitude, Is.EqualTo(3).Within(0.001));
  }
  [Test] public void CameraRelativeMovement() {
   Assert.That(Vector3.Distance(MovementMath.PlanarVelocity(Vector2.up, Vector3.right, 2),Vector3.right*2), Is.LessThan(0.001));
  }
  [Test] public void ZeroInputStops() {
   Assert.AreEqual(Vector3.zero, MovementMath.PlanarVelocity(Vector2.zero, Vector3.forward, 3));
  }
  [Test] public void AnalogInputPreservesMagnitude() {
   Assert.That(MovementMath.PlanarVelocity(new Vector2(0,0.5f),Vector3.forward,4).magnitude,Is.EqualTo(2).Within(0.001));
  }
 }
}
