using System.Security.Cryptography;
using System.Text;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record SoloScore(int Slot,string Character,int Score,bool Bot);
internal sealed record SoloResult(SoloScore[] Scores,int[] Winners);
internal sealed record SoloProbe(string Mode,int Seed,string Difficulty,int Ticks,bool Finished,int[] Scores,double[] BotDistanceMetres,
    int[] BotWindupTicks,int[] BotSocialTicks,int[] BotPositiveScoreEvents,int[] BotPenaltyEvents,int[] BotTraversalTicks,
    int[] BotElevatedTicks,double[] BotMaximumHeightMetres,string World);

// Single-match local session. AI owns slots 2-4 inside the arena; transport owns slot 1 only.
internal sealed class SoloTrainingSession
{
    internal const string DefaultMode=PracticeModeCatalog.Deathmatch;
    internal static bool Offers(string? mode)=>mode is not null&&PracticeModeCatalog.Supports(mode);
    internal string Mode{get;}
    private readonly object gate=new();
    private readonly string? grant;
    private readonly VerticalPracticeArena arena;
    private readonly VerticalMailbox mailbox=new();
    private readonly string key;
    private readonly int[] choices;
    private bool claimed;
    private readonly CancellationTokenSource cancellation=new();
    internal CancellationToken Cancelled=>cancellation.Token;
    internal bool Cancel(string? value)
    {
        lock(gate)
        {
            if(!Authorized(value))return false;
            cancellation.Cancel();return true;
        }
    }
    internal Guid MatchId{get;}
    internal string Character{get;}
    internal int AppearanceLimit{get;}
    internal TrainingDifficulty Difficulty{get;}
    internal SoloTrainingSession(Guid matchId,string key,string character,int seed,int appearanceLimit,TrainingDifficulty difficulty=TrainingDifficulty.Standard,
        string mode=DefaultMode,string? profileGrant=null)
    {
        if(matchId==Guid.Empty||!ValidKey(key)||appearanceLimit is not (4 or 6 or 8)||!Offers(mode))
            throw new ArgumentException("Invalid solo training configuration.");
        int appearance=VerticalAvatarCatalog.Resolve(8,"social-v2",character,null);
        if(appearance<0)throw new ArgumentException("Unknown training character.");
        _ = TrainingBotPolicy.For(difficulty);
        MatchId=matchId;Mode=mode;this.key=key;Character=character;AppearanceLimit=appearanceLimit;Difficulty=difficulty;
        grant=profileGrant;
        var random=new Random(unchecked(seed^0x39B7));
        choices=new[]{appearance,random.Next(8),random.Next(8),random.Next(8)};
        var d=VerticalDistrict.CreateV3();
        arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),Mode,seed,d.Roster.Spawns,
            d.Roster.Civilians,movingCrowd:true,selectedAppearances:choices,
            appearanceLimit:appearanceLimit,catalogSize:8,soloTraining:true,trainingDifficulty:difficulty);
    }
    private static bool ValidKey(string? value)=>value is {Length:64}&&value.All(Uri.IsHexDigit);
    private bool Authorized(string? value)=>ValidKey(value)&&CryptographicOperations.FixedTimeEquals(
        Encoding.ASCII.GetBytes(key),Encoding.ASCII.GetBytes(value!));
    internal bool TryClaim(Guid match,string? value)
    {
        lock(gate)
        {
            if(cancellation.IsCancellationRequested||claimed||match!=MatchId||!Authorized(value))return false;
            claimed=true;return true;
        }
    }
    internal bool Finished{get{lock(gate)return arena.Finished;}}
    internal MatchTally Tally(int slot){lock(gate)return arena.TallyFor(slot);}
    internal byte[] Initial(){lock(gate)return VerticalStudyExport.Snapshot(arena,1,Mode);}
    internal bool Offer(VerticalIntent intent)
    {lock(gate)return !cancellation.IsCancellationRequested&&claimed&&!arena.Finished&&mailbox.Offer(1,intent);}
    internal byte[] Advance()
    {
        lock(gate)
        {
            cancellation.Token.ThrowIfCancellationRequested();
            foreach(var command in mailbox.Take())arena.Submit(1,command.Intent);
            arena.Step();
            mailbox.Observe(new[]{arena.PrivateFor(1).Ack,0,0,0});
            return VerticalStudyExport.Snapshot(arena,1,Mode);
        }
    }
    internal SoloResult? Result(string? value)
    {
        lock(gate)
        {
            if(!claimed||!Authorized(value)||!arena.Finished)return null;
            var scores=Enumerable.Range(1,4).Select(s=>new SoloScore(s,VerticalAvatarCatalog.IdAt(choices[s-1]),arena.PrivateFor(s).Score,s!=1)).ToArray();
            return new SoloResult(scores,arena.Winners());
        }
    }

    // Only the training server's own simulation decides what is saved to an account.
    internal TrainingReport? Report()
    {
        lock(gate)
        {
            if(grant is null||!claimed||!arena.Finished)return null;
            var scores=Enumerable.Range(1,4).Select(s=>arena.PrivateFor(s).Score).ToArray();
            // Manhunt is won by a team of two; every other mode by a player.
            var winners=arena.Winners();
            bool won=winners.Contains(1);
            int side=Mode==PracticeModeCatalog.Manhunt?2:1;
            int place=side==2?won?1:2:1+scores.Count(s=>s>scores[0]);
            var tally=arena.TallyFor(1);
            return new TrainingReport(grant,MatchId,Mode,TrainingBotPolicy.Id(Difficulty),VerticalAvatarCatalog.IdAt(choices[0]),
                scores[0],place,!won?"Defeat":winners.Length>side?"Draw":"Victory",
                tally.Targets,tally.Mistakes,tally.Falls);
        }
    }

    internal static SoloProbe Measure(int seed,TrainingDifficulty difficulty,int seconds=480)
    {
        if(seconds is <30 or >480)throw new ArgumentOutOfRangeException(nameof(seconds));
        var d=VerticalDistrict.CreateV3();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),DefaultMode,seed,d.Roster.Spawns,
            d.Roster.Civilians,seconds:seconds,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true,
            trainingDifficulty:difficulty);
        var distance=new double[3];var attacks=new int[3];var social=new int[3];var positive=new int[3];var penalties=new int[3];
        var traversal=new int[3];var elevated=new int[3];var maxHeight=new double[3];
        var previous=Enumerable.Range(2,3).Select(a.PrivateFor).ToArray();
        int expected=seconds*30;
        for(int tick=0;tick<expected;tick++)
        {
            a.Step();
            var publicBodies=a.PublicSnapshot();
            for(int i=0;i<3;i++)
            {
                var current=a.PrivateFor(i+2);
                var body=publicBodies.Single(b=>b.EntityId==current.EntityId);
                if(previous[i].Alive&&current.Alive)distance[i]+=previous[i].Position.Distance(current.Position);
                if(body.Windup)attacks[i]++;
                if(body.Visible&&body.Motion==TraversalState.Traversing)traversal[i]++;
                if(body.Visible&&body.Position.Height>.25f)elevated[i]++;
                if(body.Visible)maxHeight[i]=Math.Max(maxHeight[i],body.Position.Height);
                if(current.Social)social[i]++;
                if(current.Score>previous[i].Score)positive[i]++;
                if(current.Score<previous[i].Score)penalties[i]++;
                previous[i]=current;
            }
        }
        if(!a.Finished||a.Tick!=expected||distance.Any(v=>!double.IsFinite(v))||
           (seconds==480&&(distance.Any(v=>v<1)||attacks.Sum()==0)))
            throw new InvalidOperationException("Solo match did not finish with active opponents.");
        return new SoloProbe(DefaultMode,seed,TrainingBotPolicy.Id(difficulty),a.Tick,a.Finished,
            Enumerable.Range(1,4).Select(s=>a.PrivateFor(s).Score).ToArray(),distance,attacks,social,positive,penalties,
            traversal,elevated,maxHeight,"managed-reference");
    }
    internal static void Probe()=>Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(Measure(19,TrainingDifficulty.Standard),SoloTrainingHost.Wire));
    internal static void Benchmark()
    {
        var results=(from seed in new[]{19,43,91}
                     from difficulty in new[]{TrainingDifficulty.Beginner,TrainingDifficulty.Standard,TrainingDifficulty.Expert}
                     select Measure(seed,difficulty)).ToArray();
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(results,SoloTrainingHost.Wire));
    }
}
