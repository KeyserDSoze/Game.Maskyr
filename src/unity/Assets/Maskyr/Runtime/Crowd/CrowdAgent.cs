using UnityEngine;
using Maskyr.Gameplay;

namespace Maskyr.Crowd
{
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class CrowdAgent : MonoBehaviour
    {
        private CrowdRoute route;
        private PlayerMotor motor;
        private System.Random random;
        private int target, direction = 1;
        private float pace, pause, stalled;

        public void Initialize(CrowdRoute path, CrowdSpawn spawn)
        {
            route = path;
            target = spawn.NextPoint;
            pace = spawn.Pace;
            random = new System.Random(spawn.Seed);
            motor = GetComponent<PlayerMotor>();
        }

        public void Tick(float dt)
        {
            if (route == null || dt <= 0) return;
            if (pause > 0)
            {
                pause -= dt;
                motor.Step(Vector2.zero, Vector3.forward, dt);
                return;
            }

            var delta = route.Point(target) - transform.position;
            delta.y = 0;
            if (delta.sqrMagnitude < 0.12f * 0.12f)
            {
                target = (target + direction + route.Count) % route.Count;
                pause = 0.25f + (float)random.NextDouble() * 1.5f;
                stalled = 0;
                motor.Step(Vector2.zero, Vector3.forward, dt);
                return;
            }

            var axis = new Vector2(delta.x, delta.z).normalized;
            // Do not overshoot the next waypoint even when a frame is unusually long.
            var input = axis * Mathf.Min(pace, delta.magnitude / Mathf.Max(0.001f, motor.Speed * dt));
            motor.Step(input, Vector3.forward, dt);
            stalled = motor.PlanarSpeed < 0.05f ? stalled + dt : 0;
            if (stalled >= 2)
            {
                // Turn back on the same segment instead of teleporting through an obstacle.
                target = (target - direction + route.Count) % route.Count;
                direction = -direction;
                pause = 0.5f + (float)random.NextDouble();
                stalled = 0;
            }
        }
    }
}
