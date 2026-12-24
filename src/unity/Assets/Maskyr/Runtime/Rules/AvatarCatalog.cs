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

    // Explicit local practice catalog, separate from persisted progression and ranked v1.
    public static class VerticalAvatarCatalog
    {
        public const int LegacyCount=4,ExpandedCount=8;
        public const string ExpandedVersion="social-v2";
        // Townsfolk with a fixed role have looks of their own, which no player can choose.
        public const int KeeperLook=8,ShopwomanLook=9,LordLook=10,GuardLook=11,PreacherLook=12;
        public static bool IsRoleLook(int index)=>index>=KeeperLook&&index<=PreacherLook;
        private static readonly string[] Extra={"merchant","scholar","artisan","pilgrim"};
        public static bool ValidSize(int size)=>size==LegacyCount||size==ExpandedCount;
        public static bool ValidIndex(int index,int size)=>ValidSize(size)&&index>=0&&index<size;
        public static string IdAt(int index)
        {
            if(!ValidIndex(index,ExpandedCount))throw new ArgumentOutOfRangeException(nameof(index));
            return index<LegacyCount?AvatarCatalog.At(index).Id:Extra[index-LegacyCount];
        }
#nullable enable
        public static int Resolve(int size,string? version,string? choice,string? saved)
        {
            if(!ValidSize(size))return -1;
            if(size==LegacyCount)return version==null&&choice==null?AvatarCatalog.IndexOf(saved):-1;
            if(version!=ExpandedVersion)return -1;
            var id=choice??saved;
            for(int i=0;i<size;i++)if(string.Equals(id,IdAt(i),StringComparison.Ordinal))return i;
            return -1;
        }
#nullable restore
    }
}
