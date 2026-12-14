using System.Collections.Generic;
using System.IO;
using Maskyr.Rules;

namespace Maskyr.Networking
{
    // Reject malformed or unknown map snapshots before allocating presentation objects.
    public static class SnapshotValidation
    {
        public static string Map(string map)
        {
            if(string.IsNullOrEmpty(map)||map==ArenaLayout.Flat)return ArenaLayout.Flat;
            if(map==ArenaLayout.Courtyard)return ArenaLayout.Courtyard;
            throw new InvalidDataException("Unknown map version.");
        }
        public static void ValidateEffects(SnapshotMessage frame)
        {
            Map(frame.map);
            if(frame.entities!=null&&frame.entities.Length>SceneBridgeCodec.MaxCrowd+8)
                throw new InvalidDataException("Entity population exceeds protocol limit.");
            if(frame.smoke==null)return;
            if(frame.smoke.Length>4)throw new InvalidDataException("Too many smoke effects.");
            var ids=new HashSet<int>();
            foreach(var smoke in frame.smoke)
                if(smoke==null||smoke.effectId<=0||!ids.Add(smoke.effectId)||
                    !(smoke.x>=-12.01f&&smoke.x<=12.01f)||!(smoke.z>=-10.01f&&smoke.z<=10.01f)||
                    smoke.radius!=3||smoke.endsAtMs<0)
                    throw new InvalidDataException("Invalid smoke effect.");
        }
    }
}
