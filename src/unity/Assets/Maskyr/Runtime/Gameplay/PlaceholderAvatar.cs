using UnityEngine;

namespace Maskyr.Gameplay
{
    // One shared presentation path for player and pedestrian prototypes.
    public static class PlaceholderAvatar
    {
        public static void AddTo(GameObject actor)
        {
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Placeholder character";
            visual.transform.SetParent(actor.transform, false);
            var collider = visual.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Object.Destroy(collider);
            else Object.DestroyImmediate(collider);
        }
    }
}
