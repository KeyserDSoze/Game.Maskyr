using UnityEngine;
using UnityEngine.InputSystem;
namespace Maskyr.Gameplay
{
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class LocalInput : MonoBehaviour
    {
        [SerializeField] private Transform view;
        public void SetView(Transform cameraTransform) => view = cameraTransform;
        private void Update()
        {
            var keyboard = Keyboard.current;
            var axis = Vector2.zero;
            if (keyboard != null)
            {
                axis.x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
                axis.y = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
                axis = Vector2.ClampMagnitude(axis, 1);
                if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed) axis *= 0.5f;
            }
            if (Gamepad.current != null && Gamepad.current.leftStick.ReadValue().sqrMagnitude > axis.sqrMagnitude)
                axis = Gamepad.current.leftStick.ReadValue();
            GetComponent<PlayerMotor>().Step(axis, view ? view.forward : Vector3.forward, Time.deltaTime);
        }
    }
}
