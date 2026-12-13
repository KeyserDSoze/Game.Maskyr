using UnityEngine;
namespace Maskyr.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField, Min(0)] private float speed = 3.2f;
        [SerializeField, Min(0)] private float turnSpeed = 720;
        private float vertical;
        public void Step(Vector2 input, Vector3 forward, float dt)
        {
            if (dt <= 0) return;
            var controller = GetComponent<CharacterController>();
            var velocity = MovementMath.PlanarVelocity(input, forward, speed);
            if (controller.isGrounded && vertical < 0) vertical = -2;
            vertical += Physics.gravity.y * dt;
            controller.Move((velocity + Vector3.up * vertical) * dt);
            if (velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(velocity), turnSpeed * dt);
        }
    }
}
