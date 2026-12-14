using UnityEngine;

namespace Maskyr.Gameplay
{
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PracticeActor : MonoBehaviour
    {
        public int Id { get; private set; }
        public bool Visible { get; private set; } = true;
        public void Initialize(int id) => Id = id;

        public void SetHidden()
        {
            Visible = false;
            GetComponent<CharacterController>().enabled = false;
            var input = GetComponent<LocalInput>();
            if (input) input.enabled = false;
            var abilities = GetComponent<PracticeAbilities>();
            if (abilities) abilities.enabled = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            GetComponent<PlayerMotor>().ResetMotion();
        }

        public void Respawn(Vector3 position)
        {
            var controller = GetComponent<CharacterController>();
            controller.enabled = false;
            transform.position = position;
            GetComponent<PlayerMotor>().ResetMotion();
            controller.enabled = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = true;
            var input = GetComponent<LocalInput>();
            if (input) input.enabled = true;
            var abilities = GetComponent<PracticeAbilities>();
            if (abilities) abilities.enabled = true;
            Visible = true;
        }
    }
}
