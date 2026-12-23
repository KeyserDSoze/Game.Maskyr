using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class NativeFrameContractTests
{
    // Runs a player at every doorway and bridge mouth, weaving enough to step around whatever is in the way.
    [Fact]
    public void TheClientAcceptsEveryFrameAroundDoorsAndBridges()
    {
        var d=VerticalDistrict.CreateV3();
        var refused=new List<string>();
        foreach(var link in d.Links.Where(l=>l.Kind==TraversalKind.Door))
        {
            var aim=link.WindowExit&&link.WindowHang.HasValue?link.WindowHang.Value:link.Exit;
            float dx=aim.X-link.Entry.X,dz=aim.Z-link.Entry.Z,length=MathF.Sqrt(dx*dx+dz*dz);
            if(length<.1f)continue;
            dx/=length;dz/=length;
            for(int seed=0;seed<6;seed++)
            {
                var random=new Random(seed*7919+link.Id);
                float side=(float)(random.NextDouble()*1.6-.8),back=(float)(random.NextDouble()*1.6);
                var start=new SpatialPoint(link.Entry.X-dx*back-dz*side,link.Entry.Z-dz*back+dx*side,link.Entry.Height);
                VerticalPracticeArena arena;
                try
                {
                    var spawns=d.Roster.Spawns.Select(s=>s.Slot==1?new SpatialSpawn(1,start,link.From):s).ToArray();
                    arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",seed,spawns,d.Roster.Civilians,
                        movingCrowd:true,catalogSize:8);
                }
                // Some random starts fall inside a wall or a person.
                catch(InvalidOperationException){continue;}
                var client=new NativeFrameContract();
                float x=dx,z=dz;
                for(int tick=1;tick<=150;tick++)
                {
                    if(tick%12==0)
                    {double a=Math.Atan2(dz,dx)+(random.NextDouble()-.5)*2.4;x=(float)Math.Cos(a);z=(float)Math.Sin(a);}
                    arena.Submit(1,new VerticalIntent(tick,x,z,seed%2==0,VerticalAction.None));
                    arena.Step();
                    var why=client.Refusal(VerticalStudyExport.Snapshot(arena,1,"deathmatch"),tick);
                    if(why==null)continue;
                    refused.Add($"link {link.Id} seed {seed} tick {tick}: {why}");break;
                }
            }
        }
        Assert.Empty(refused);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheClientAcceptsEveryFrameOfAWanderingSoloMatch(int seed)
    {
        var key=new string('a',64);
        var session=new SoloTrainingSession(Guid.NewGuid(),key,"merchant",seed,8);
        Assert.True(session.TryClaim(session.MatchId,key));
        var client=new NativeFrameContract();
        var random=new Random(seed);float x=0,z=1;bool run=false;
        for(int tick=1;tick<=14400;tick++)
        {
            if(tick%25==0){double a=random.NextDouble()*Math.PI*2;x=(float)Math.Cos(a);z=(float)Math.Sin(a);run=random.Next(2)==0;}
            var action=random.Next(40) switch
            {0=>VerticalAction.Jump,1=>VerticalAction.Interact,2=>VerticalAction.Strike,3=>VerticalAction.Release,_=>VerticalAction.None};
            session.Offer(new VerticalIntent(tick,x,z,run,action,0,0));
            var why=client.Refusal(session.Advance(),tick);
            Assert.True(why==null,$"tick {tick}: {why}");
        }
    }
}
