using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record SoloScore(int Slot,string Character,int Score,bool Bot,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]string? Name=null);
internal sealed record SoloResult(SoloScore[] Scores,int[] Winners,int You=1);
// A person in a match: their one-use ticket, look, account grant and name.
internal sealed record TrainingSeat(string Key,string Character,string? Grant=null,string Name="");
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
    private readonly TrainingSeat[] seats;
    private readonly VerticalPracticeArena arena;
    private readonly VerticalMailbox mailbox=new();
    private readonly int[] choices;
    private readonly int[] acks=new int[4];
    private readonly bool[] claimed=new bool[4],left=new bool[4];
    private readonly CancellationTokenSource cancellation=new();
    internal CancellationToken Cancelled=>cancellation.Token;
    internal bool Cancel(string? value)
    {
        lock(gate)
        {
            if(SlotOf(value)==0)return false;
            cancellation.Cancel();return true;
        }
    }
    internal Guid MatchId{get;}
    internal int Humans=>seats.Length;
    internal string Character=>seats[0].Character;
    internal string Look(int slot)=>VerticalAvatarCatalog.IdAt(choices[slot-1]);
    internal int AppearanceLimit{get;}
    internal TrainingDifficulty Difficulty{get;}
    internal SoloTrainingSession(Guid matchId,string key,string character,int seed,int appearanceLimit,TrainingDifficulty difficulty=TrainingDifficulty.Standard,
        string mode=DefaultMode,string? profileGrant=null)
        :this(matchId,new[]{new TrainingSeat(key,character,profileGrant)},seed,appearanceLimit,difficulty,mode){}
    internal SoloTrainingSession(Guid matchId,IReadOnlyList<TrainingSeat> people,int seed,int appearanceLimit,TrainingDifficulty difficulty,string mode)
    {
        if(matchId==Guid.Empty||people.Count is <1 or >4||people.Any(p=>!ValidKey(p.Key))||
           people.Select(p=>p.Key).Distinct().Count()!=people.Count||appearanceLimit is not (4 or 6 or 8)||!Offers(mode))
            throw new ArgumentException("Invalid solo training configuration.");
        seats=people.ToArray();
        var looks=seats.Select(p=>VerticalAvatarCatalog.Resolve(8,"social-v2",p.Character,null)).ToArray();
        if(looks.Any(look=>look<0))throw new ArgumentException("Unknown training character.");
        _ = TrainingBotPolicy.For(difficulty);
        MatchId=matchId;Mode=mode;AppearanceLimit=appearanceLimit;Difficulty=difficulty;
        var random=new Random(unchecked(seed^0x39B7));
        choices=Enumerable.Range(0,4).Select(i=>i<looks.Length?looks[i]:random.Next(8)).ToArray();
        var d=VerticalDistrict.CreateV3();
        arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),Mode,seed,d.Roster.Spawns,
            d.Roster.Civilians,movingCrowd:true,selectedAppearances:choices,
            appearanceLimit:appearanceLimit,catalogSize:8,soloTraining:true,trainingDifficulty:difficulty,trainingHumans:seats.Length);
    }
    private static bool ValidKey(string? value)=>value is {Length:64}&&value.All(Uri.IsHexDigit);
    private int SlotOf(string? value)
    {
        if(!ValidKey(value))return 0;
        var offered=Encoding.ASCII.GetBytes(value!);
        for(int i=0;i<seats.Length;i++)
            if(CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(seats[i].Key),offered))return i+1;
        return 0;
    }
    internal bool TryClaim(Guid match,string? value)=>TrySit(match,value,out _);
    internal bool TrySit(Guid match,string? value,out int slot)
    {
        lock(gate)
        {
            slot=SlotOf(value);
            if(cancellation.IsCancellationRequested||match!=MatchId||slot==0||claimed[slot-1]||left[slot-1]){slot=0;return false;}
            claimed[slot-1]=true;return true;
        }
    }
    // The computer plays on for someone who dropped, or never arrived.
    internal void HandToComputer(int slot)
    {
        lock(gate){left[slot-1]=true;arena.HandToComputer(slot);}
    }
    internal bool Finished{get{lock(gate)return arena.Finished;}}
    internal MatchTally Tally(int slot){lock(gate)return arena.TallyFor(slot);}
    internal byte[] Initial(int slot=1){lock(gate)return VerticalStudyExport.Snapshot(arena,slot,Mode);}
    internal bool Offer(VerticalIntent intent)=>Offer(1,intent);
    internal bool Offer(int slot,VerticalIntent intent)
    {
        lock(gate)return !cancellation.IsCancellationRequested&&claimed[slot-1]&&!left[slot-1]&&
            !arena.Finished&&mailbox.Offer(slot,intent);
    }
    internal void Step()
    {
        lock(gate)
        {
            cancellation.Token.ThrowIfCancellationRequested();
            foreach(var command in mailbox.Take())arena.Submit(command.Slot,command.Intent);
            arena.Step();
            // A seat handed to the computer keeps the last command its player sent.
            for(int slot=1;slot<=seats.Length;slot++)if(!left[slot-1])acks[slot-1]=arena.PrivateFor(slot).Ack;
            mailbox.Observe(acks);
        }
    }
    internal byte[] Advance()
    {
        lock(gate){Step();return VerticalStudyExport.Snapshot(arena,1,Mode);}
    }
    internal SoloResult? Result(string? value)
    {
        lock(gate)
        {
            int you=SlotOf(value);
            if(you==0||!claimed[you-1]||!arena.Finished)return null;
            var scores=Enumerable.Range(1,4).Select(s=>
            {
                bool computer=s>seats.Length||left[s-1];
                return new SoloScore(s,VerticalAvatarCatalog.IdAt(choices[s-1]),arena.PrivateFor(s).Score,computer,
                    computer||seats[s-1].Name.Length==0?null:seats[s-1].Name);
            }).ToArray();
            return new SoloResult(scores,arena.Winners(),you);
        }
    }

    // Only the training server's own simulation decides what is saved to an account.
    internal TrainingReport? Report(int slot=1)
    {
        lock(gate)
        {
            var seat=seats[slot-1];
            if(seat.Grant is null||!claimed[slot-1]||left[slot-1]||!arena.Finished)return null;
            var scores=Enumerable.Range(1,4).Select(s=>arena.PrivateFor(s).Score).ToArray();
            // Manhunt is won by a team of two; every other mode by a player.
            var winners=arena.Winners();
            bool won=winners.Contains(slot);
            int side=Mode==PracticeModeCatalog.Manhunt?2:1,score=scores[slot-1];
            int place=side==2?won?1:2:1+scores.Count(s=>s>score);
            var tally=arena.TallyFor(slot);
            return new TrainingReport(seat.Grant,MatchId,Mode,TrainingBotPolicy.Id(Difficulty),VerticalAvatarCatalog.IdAt(choices[slot-1]),
                score,place,!won?"Defeat":winners.Length>side?"Draw":"Victory",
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
