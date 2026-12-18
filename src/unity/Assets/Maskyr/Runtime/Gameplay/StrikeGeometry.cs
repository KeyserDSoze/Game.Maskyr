using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Gameplay
{
    public static class StrikeGeometry
    {
        public static StrikeCandidate Observe(Transform actor, Transform victim, int key)
        {
            var delta = victim.position - actor.position;
            var distance = delta.magnitude;
            var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            var alignment = flat.sqrMagnitude < 0.0001f ? -1 :
                Mathf.Clamp(Vector3.Dot(actor.forward, flat.normalized), -1, 1);
            if (distance < 0.001f || Mathf.Abs(delta.y) > 1f)
                return new StrikeCandidate(key, distance, alignment, false);
            var origin = actor.position;
            // Center-to-center ray, ignoring only the attacker's own collider(s).
            // A third person or environmental collider blocks the interaction.
            var hits = Physics.RaycastAll(origin, delta / distance, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var t = hit.collider.transform;
                if (t == actor || t.IsChildOf(actor) || t == victim || t.IsChildOf(victim)) continue;
                return new StrikeCandidate(key, distance, alignment, false);
            }
            return new StrikeCandidate(key, distance, alignment, true);
        }
    }
}
