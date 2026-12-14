using Maskyr.Art;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Gameplay
{
    // Compatibility facade for old scene generators and new articulated avatars.
    public static class PlaceholderAvatar
    {
        public static void SetAppearance(GameObject actor,int index)
        {
            AvatarCatalog.At(index);
            AddTo(actor);
            actor.GetComponent<AvatarPresentation>().SetArchetype(index);
        }

        public static void AddTo(GameObject actor)
        {
            if(!actor.GetComponent<AvatarPresentation>()) actor.AddComponent<AvatarPresentation>();
            // A simple editor preview until the runtime visual builder runs.
            if(Application.isPlaying || actor.transform.Find("Placeholder character")) return;
            var visual=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name="Placeholder character";
            visual.transform.SetParent(actor.transform,false);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
        }
    }
}
