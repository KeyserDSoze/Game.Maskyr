using UnityEngine;
namespace Maskyr.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField, Min(0)] private float speed = 3.2f;
        [SerializeField, Min(0)] private float turnSpeed = 720;
        private float vertical;
        public float Speed => speed;
        public float PlanarSpeed { get; private set; }
        public void ResetMotion() { vertical = 0; PlanarSpeed = 0; }
        public void Step(Vector2 input, Vector3 forward, float dt)
        {
            if (dt <= 0) return;
            var controller = GetComponent<CharacterController>();
            var velocity = MovementMath.PlanarVelocity(input, forward, speed);
            if (controller.isGrounded && vertical < 0) vertical = -2;
            vertical += Physics.gravity.y * dt;
            var before = transform.position;
            controller.Move((velocity + Vector3.up * vertical) * dt);
            var actual = transform.position - before;
            actual.y = 0;
            PlanarSpeed = actual.magnitude / dt;
            if (velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(velocity), turnSpeed * dt);
        }
    }
}
