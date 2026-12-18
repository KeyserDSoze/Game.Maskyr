using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Editor tooling only: canonical static collision dimensions in metres.
internal static class UnrealLayoutExport
{
    internal static byte[] Serialize()=>JsonSerializer.SerializeToUtf8Bytes(new
    {
        version=1,map=ArenaLayout.Courtyard,
        obstacles=ArenaLayout.Obstacles.Select(b=>new{x=b.X,z=b.Z,width=b.Width,depth=b.Depth,height=b.Height}).ToArray(),
        spawns=ArenaLayout.Spawns.Select(p=>new{x=p.X,z=p.Z}).ToArray()
    });
    internal static void Write(string path)=>File.WriteAllBytes(Path.GetFullPath(path),Serialize());
}
