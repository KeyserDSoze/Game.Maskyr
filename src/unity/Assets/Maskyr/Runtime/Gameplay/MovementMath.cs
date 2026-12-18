using UnityEngine;
namespace Maskyr.Gameplay
{
    public static class MovementMath
    {
        public static Vector3 PlanarVelocity(Vector2 input, Vector3 forward, float speed)
        {
            forward.y = 0;
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            input = Vector2.ClampMagnitude(input, 1);
            return (right * input.x + forward * input.y) * Mathf.Max(0, speed);
        }
    }
}
