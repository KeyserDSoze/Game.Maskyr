using UnityEngine;

namespace Maskyr.Art
{
    // One persistent palette for all actors, independent of player/NPC classification.
    public sealed class AvatarMaterialPalette : ScriptableObject
    {
        public Material cloth,leather,linen,skin,metal;
    }
}
