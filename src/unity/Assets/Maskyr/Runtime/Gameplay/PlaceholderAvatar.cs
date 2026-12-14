using UnityEngine;

namespace Maskyr.Gameplay
{
    // One shared presentation path for player and pedestrian prototypes.
    public static class PlaceholderAvatar
    {
        private static readonly Color[] Colors =
        {
            new Color(0.55f,0.20f,0.16f), new Color(0.20f,0.37f,0.55f),
            new Color(0.26f,0.45f,0.28f), new Color(0.58f,0.44f,0.20f)
        };
        public static void SetAppearance(GameObject actor, int index)
        {
            var color = Colors[index % Colors.Length];
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
            {
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_Color", color);
                block.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(block);
            }
        }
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
