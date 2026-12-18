using Maskyr.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Maskyr.Gameplay
{
    // Private offline status-only exercise; does not yet spawn smoke or change appearance.
    public sealed class PracticeAbilities : MonoBehaviour
    {
        private AbilityRuntime runtime;
        private double started;
        private long Now => (long)((Time.timeAsDouble - started) * 1000);
        private void Awake()
        {
            runtime = AbilityRuntime.CreateAlpha();
            runtime.Equip(1, new[] { "disguise", "smoke" }, new[] { "disguise", "smoke" }, 2);
            started = Time.timeAsDouble;
        }
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.qKey.wasPressedThisFrame) runtime.Activate(1, "disguise", Now);
            if (keyboard.fKey.wasPressedThisFrame) runtime.Activate(1, "smoke", Now);
        }
        public bool IsActive(string id) => runtime != null && runtime.IsActive(1, id, Now);
        public long Cooldown(string id) => runtime == null ? 0 : runtime.RemainingCooldown(1, id, Now);
    }
}
