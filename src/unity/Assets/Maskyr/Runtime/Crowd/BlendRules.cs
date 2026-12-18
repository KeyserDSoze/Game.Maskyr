using UnityEngine;

namespace Maskyr.Crowd
{
    public static class BlendRules
    {
        public static bool IsNearby(Vector3 a, Vector3 b, float radius, float heightTolerance)
        {
            if (radius < 0 || heightTolerance < 0) return false;
            var delta = b - a;
            return Mathf.Abs(delta.y) <= heightTolerance &&
                delta.x * delta.x + delta.z * delta.z <= radius * radius;
        }

        public static bool IsBlended(int nearby, float speed, int minimum, float maximumSpeed) =>
            minimum > 0 && nearby >= minimum && speed >= 0 && speed <= maximumSpeed &&
            !float.IsInfinity(speed) && !float.IsInfinity(maximumSpeed);
    }
}
