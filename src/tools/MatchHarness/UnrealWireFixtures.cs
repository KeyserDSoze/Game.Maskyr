using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Test-only deterministic projections through the actual public wire serializer.
// No admission credentials, persistence, real users or network listener.
internal sealed record UnrealWireSample(int HighestSent,string Json);
internal sealed record UnrealWireCase(string Mode,int Slot,bool RedactedAbort,int Crowd,UnrealWireSample[] Frames,bool Ranked=false);
internal static class UnrealWireFixtures
{
    internal static UnrealWireCase[] Build()
    {
        var cases=new List<UnrealWireCase>();
        foreach(string mode in new[]{"deathmatch","wanted","assassinate","manhunt"})
        {
            const int crowd=4;
            var arena=new AuthoritativeArena(new[]{1,2,3,4},crowd,1741,480,new FlatArenaWorld(),mode);
            var samples=Enumerable.Range(0,4).Select(_=>new List<UnrealWireSample>()).ToArray();
            for(int i=0;i<4;i++)samples[i].Add(Waiting(mode));
            Append(arena,mode,samples,0);
            for(int slot=1;slot<=4;slot++)
                arena.Submit(slot,new ArenaInput(1,slot%2==0?1:0,slot%2==0?0:1,false,2));
            arena.Step();
            Append(arena,mode,samples,1);
            while(arena.Tick<9)arena.Step();
            Append(arena,mode,samples,1);
            for(int i=0;i<4;i++)
                cases.Add(new UnrealWireCase(mode,i+1,true,crowd,
                    samples[i].Append(new UnrealWireSample(1,Encode(new SnapshotFrame(1,"aborted",0,480000,[],null,Mode:mode)))).ToArray()));
            while(arena.Tick<7200)arena.Step();
            Append(arena,mode,samples,1);
            while(!arena.Finished)arena.Step();
            Append(arena,mode,samples,1);
            for(int i=0;i<4;i++)cases.Add(new UnrealWireCase(mode,i+1,false,crowd,samples[i].ToArray()));
        }
        var dense=new AuthoritativeArena(new[]{1,2,3,4},300,1741,480,new FlatArenaWorld(),"deathmatch");
        cases.Add(new UnrealWireCase("deathmatch",1,false,300,new[]{Waiting("deathmatch"),Sample(dense,"deathmatch",1,0)}));
        var ranked=new AuthoritativeArena(new[]{1,2,3,4},4,1741,480,new FlatArenaWorld(),"deathmatch",
            new[]{new ArenaLoadout(1,0,3),new ArenaLoadout(2,1,2),new ArenaLoadout(3,2,4),new ArenaLoadout(4,3,128)});
        var restricted=Enumerable.Range(0,4).Select(_=>new List<UnrealWireSample>{Waiting("deathmatch")}).ToArray();
        Append(ranked,"deathmatch",restricted,0);
        while(!ranked.Finished)ranked.Step();
        for(int i=0;i<4;i++)
        {
            var terminal=Sample(ranked,"deathmatch",i+1,0);
            var settling=Sample(ranked,"deathmatch",i+1,0,"settling");
            cases.Add(new UnrealWireCase("deathmatch",i+1,false,4,restricted[i].Append(settling).Append(terminal).ToArray(),true));
            cases.Add(new UnrealWireCase("deathmatch",i+1,false,4,restricted[i].Append(settling)
                .Append(Sample(ranked,"deathmatch",i+1,0,"unconfirmed")).ToArray(),true));
        }
        return cases.ToArray();
    }
    private static UnrealWireSample Waiting(string mode)=>new(0,
        Encode(new SnapshotFrame(1,"waiting",0,480000,[],null,Mode:mode)));
    private static void Append(AuthoritativeArena arena,string mode,List<UnrealWireSample>[] samples,int sent)
    {
        for(int i=0;i<4;i++)samples[i].Add(Sample(arena,mode,i+1,sent));
    }
    private static UnrealWireSample Sample(AuthoritativeArena arena,string mode,int slot,int sent,string? terminalState=null)
    {
        string? outcome=null;
        if(arena.Finished&&terminalState is null)
        {
            var winners=arena.Winners();
            outcome=!winners.Contains(slot)?"loss":winners.Length==(mode=="manhunt"?2:1)?"win":"draw";
        }
        var frame=new SnapshotFrame(1,terminalState??(arena.Finished?"finished":"running"),arena.Tick,arena.RemainingMs,
            arena.PublicSnapshot(),arena.PrivateFor(slot),outcome,arena.PublicSmoke(),ArenaLayout.Flat,mode);
        return new UnrealWireSample(sent,Encode(frame));
    }
    private static string Encode(SnapshotFrame frame)=>System.Text.Encoding.UTF8.GetString(SocketGateway.EncodeFrame(frame));
    internal static byte[] Serialize(UnrealWireCase[] cases)=>JsonSerializer.SerializeToUtf8Bytes(cases,new JsonSerializerOptions(JsonSerializerDefaults.Web));
    internal static void Write(string path)=>File.WriteAllBytes(Path.GetFullPath(path),Serialize(Build()));
}
