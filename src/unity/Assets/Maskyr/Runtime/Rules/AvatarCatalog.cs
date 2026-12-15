using System;

namespace Maskyr.Rules
{
    public readonly struct AvatarDefinition
    {
        public readonly string Id;
        public readonly int UnlockLevel;
        public AvatarDefinition(string id,int unlockLevel)
        { Id=id; UnlockLevel=unlockLevel; }
    }

    // Presentation IDs correspond to the backend alpha-v1 catalog.
    // These unlock levels are reference metadata, never a client authorization decision.
    public static class AvatarCatalog
    {
        private static readonly AvatarDefinition[] Entries =
        {
            new AvatarDefinition("noble",1),
            new AvatarDefinition("alchemist",3),
            new AvatarDefinition("mercenary",6),
            new AvatarDefinition("phantom",10)
        };
        public static int Count=>Entries.Length;
#nullable enable
        public static int IndexOf(string? id)=>Array.FindIndex(Entries,e=>string.Equals(e.Id,id,StringComparison.Ordinal));
#nullable restore
        public static AvatarDefinition At(int index)
        {
            if(index<0 || index>=Count) throw new ArgumentOutOfRangeException(nameof(index));
            return Entries[index];
        }
        public static int CrowdIndex(int ordinal)
        {
            if(ordinal<0) throw new ArgumentOutOfRangeException(nameof(ordinal));
            return ordinal%Count;
        }
    }
}
