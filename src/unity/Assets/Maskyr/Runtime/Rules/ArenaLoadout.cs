using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Private startup contract; a client command cannot alter its slots, appearance or skills.
    public readonly struct ArenaLoadout
    {
        public readonly int Slot,Appearance,EquippedMask;
        public ArenaLoadout(int slot,int appearance,int equippedMask)
        {Slot=slot;Appearance=appearance;EquippedMask=equippedMask;}
        public static ArenaLoadout[] Validate(IEnumerable<ArenaLoadout> source,string mode)
        {
            var entries=source.ToArray();
            if(entries.Length==0)return entries;
            if(mode!=PracticeModeCatalog.Deathmatch||entries.Length!=4||
                !entries.Select(p=>p.Slot).OrderBy(s=>s).SequenceEqual(new[]{1,2,3,4})||
                entries.Any(p=>p.Appearance<0||p.Appearance>=AvatarCatalog.Count||
                    p.EquippedMask<1||p.EquippedMask>255||CountBits(p.EquippedMask)>2))
                throw new ArgumentException("Invalid restricted arena loadouts.");
            return entries.OrderBy(p=>p.Slot).ToArray();
        }
        private static int CountBits(int value)
        {
            int count=0;while(value!=0){count+=value&1;value>>=1;}return count;
        }
        public static bool Allows(int mask,int code)=>code>=1&&code<=ArenaSkillCatalog.Count&&(mask&(1<<(code-1)))!=0;
        public static bool ValidPrivateMask(int mask)=>mask==255||(mask>=1&&mask<=255&&CountBits(mask)<=2);
        public static ArenaLoadout FromIds(int slot,string character,IEnumerable<string> skills)
        {
            int appearance=Enumerable.Range(0,AvatarCatalog.Count).FirstOrDefault(i=>AvatarCatalog.At(i).Id==character);
            if(AvatarCatalog.At(appearance).Id!=character)throw new ArgumentException("Unknown character.");
            var chosen=skills.ToArray();
            if(chosen.Length<1||chosen.Length>2||chosen.Distinct(StringComparer.Ordinal).Count()!=chosen.Length)
                throw new ArgumentException("Invalid restricted skill selection.");
            int mask=0;
            foreach(string skill in chosen)
            {
                int code=Enumerable.Range(1,ArenaSkillCatalog.Count).FirstOrDefault(i=>ArenaSkillCatalog.Id(i)==skill);
                if(code==0)throw new ArgumentException("Unknown skill.");
                mask|=1<<(code-1);
            }
            return new ArenaLoadout(slot,appearance,mask);
        }
    }
}
