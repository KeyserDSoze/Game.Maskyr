using System;
using System.Linq;

namespace Maskyr.Rules
{
    // Stable wire codes. All eight are available only in the non-rewarding practice sandbox.
    public static class ArenaSkillCatalog
    {
        public const int Count=8;
        private static readonly string[] Ids={"disguise","smoke","decoy","morph","reveal","poison","silence","blink"};
        public static bool IsValid(int code)=>code>=0&&code<=Count;
        public static string Id(int code)
        {
            if(code<1||code>Count)throw new ArgumentOutOfRangeException(nameof(code));
            return Ids[code-1];
        }
        public static AbilityRuntime CreatePractice()
        {
            var runtime=AbilityRuntime.CreateAlpha();
            runtime.Register(new AbilityDefinition("decoy",20000,6000),new TimedEffect());
            runtime.Register(new AbilityDefinition("morph",16000,6000),new TimedEffect());
            runtime.Register(new AbilityDefinition("reveal",20000,3000),new TimedEffect());
            runtime.Register(new AbilityDefinition("poison",18000,2000),new TimedEffect());
            runtime.Register(new AbilityDefinition("silence",18000,5000),new TimedEffect());
            runtime.Register(new AbilityDefinition("blink",18000,100),new TimedEffect());
            return runtime;
        }
        public static void EquipPractice(AbilityRuntime runtime,int slot)
        {
            var ids=Enumerable.Range(1,Count).Select(Id).ToArray();
            runtime.Equip(slot,ids,ids,Count);
        }
    }

    // Private own-slot projection. No role data in public entities.
    public readonly struct ArenaSkillView
    {
        public readonly long DecoyCooldownMs,MorphCooldownMs,RevealCooldownMs,PoisonCooldownMs,SilenceCooldownMs,BlinkCooldownMs;
        public readonly int RevealedEntityId;
        public readonly bool Silenced,Poisoned;
        public ArenaSkillView(long decoy,long morph,long reveal,long poison,long silence,long blink,int revealed,bool silenced,bool poisoned)
        {
            DecoyCooldownMs=decoy;MorphCooldownMs=morph;RevealCooldownMs=reveal;PoisonCooldownMs=poison;
            SilenceCooldownMs=silence;BlinkCooldownMs=blink;RevealedEntityId=revealed;Silenced=silenced;Poisoned=poisoned;
        }
    }
}
