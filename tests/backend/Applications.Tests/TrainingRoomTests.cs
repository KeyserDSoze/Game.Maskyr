using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class TrainingRoomTests
{
    private sealed class Clock:TimeProvider
    {
        private long ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>ticks;
        public void Advance(TimeSpan span)=>ticks+=span.Ticks;
    }
    private static readonly RoomSettings Settings=new("contract","standard",8);
    private static readonly string HostGrant=new('a',64),FriendGrant=new('b',64);

    private static (TrainingRooms Rooms,RoomTicket Host,RoomTicket Friend,Clock Time,List<TrainingReport> Reports) Pair()
    {
        var time=new Clock();var reports=new List<TrainingReport>();
        var rooms=new TrainingRooms(time,reports.Add);
        var host=rooms.Create("noble",Settings,HostGrant,"marco")!;
        var friend=rooms.Join(host.Code.ToLowerInvariant(),"scholar",FriendGrant,"lucia")!;
        return (rooms,host,friend,time,reports);
    }
    private static JsonElement Frame(RoomSeat seat)
    {
        byte[]? last=null;
        while(seat.Frames.TryRead(out var next))last=next;
        using var document=JsonDocument.Parse(last!);
        return document.RootElement.Clone();
    }

    [Fact]
    public void TheHostSharesACodeAndAFriendJoinsWithIt()
    {
        var (rooms,host,friend,_,_)=Pair();
        Assert.Matches("^[A-Z2-9]{6}$",host.Code);
        Assert.Equal(host.Code,friend.Code);
        Assert.Matches("^[0-9a-f]{64}$",friend.Ticket);

        var view=rooms.View(friend.Ticket)!;

        Assert.Equal((host.Code,"contract","standard",8,false,null,false),
            (view.Code,view.Mode,view.Difficulty,view.Palette,view.Playing,view.MatchId,view.Host));
        Assert.Equal(new[]{new RoomMember("marco","noble",true,false),new RoomMember("lucia","scholar",false,true)},view.Members);
        Assert.True(rooms.View(host.Ticket)!.Host);
        Assert.Null(rooms.View(new string('f',64)));
    }

    [Fact]
    public void ARoomRefusesStrangersAFifthPlayerAndBadChoices()
    {
        var (rooms,host,_,_,_)=Pair();
        Assert.Null(rooms.Join("ZZZZZZ","noble",null,""));
        Assert.Null(rooms.Join(host.Code,"stranger",null,""));
        Assert.Null(rooms.Join(host.Code,"noble","short",""));
        Assert.Null(rooms.Join(host.Code,"noble",null,"<script>"));
        Assert.NotNull(rooms.Join(host.Code,"noble",null,""));
        Assert.NotNull(rooms.Join(host.Code,"noble",null,""));
        Assert.Null(rooms.Join(host.Code,"noble",null,""));
        Assert.Null(rooms.Create("noble",Settings with{Mode="tag"},null,""));
        Assert.Null(rooms.Create("noble",Settings with{Palette=5},null,""));
        Assert.Null(rooms.Create("noble",Settings with{Difficulty="impossible"},null,""));
    }

    [Fact]
    public void OnlyTheHostChoosesTheMatchAndStartsIt()
    {
        var (rooms,host,friend,_,_)=Pair();
        Assert.True(rooms.Configure(friend.Ticket,"merchant",new RoomSettings("manhunt","expert",4)));
        var view=rooms.View(host.Ticket)!;
        Assert.Equal(("contract","merchant"),(view.Mode,view.Members[1].Character));
        Assert.True(rooms.Configure(host.Ticket,"noble",new RoomSettings("manhunt","expert",4)));
        Assert.Equal(("manhunt","expert",4),(rooms.View(friend.Ticket)!.Mode,rooms.View(friend.Ticket)!.Difficulty,rooms.View(friend.Ticket)!.Palette));
        Assert.False(rooms.Start(friend.Ticket));
        Assert.True(rooms.Start(host.Ticket));
        Assert.False(rooms.Start(host.Ticket));
        // A match under way takes nobody else.
        Assert.Null(rooms.Join(host.Code,"noble",null,""));
    }

    [Fact]
    public void EveryFriendPlaysTheirOwnSeatAndTheComputerFillsTheRest()
    {
        var (rooms,host,friend,_,_)=Pair();
        Assert.True(rooms.Start(host.Ticket));
        var id=rooms.View(friend.Ticket)!.MatchId!.Value;
        Assert.Null(rooms.Attach(id,new string('f',64),"noble"));
        Assert.Null(rooms.Attach(id,friend.Ticket,"noble"));
        var first=rooms.Attach(id,host.Ticket,"noble")!;
        Assert.Null(rooms.Attach(id,host.Ticket,"noble"));
        // Nothing moves until everyone has arrived.
        rooms.Tick();
        Assert.Equal("waiting",Frame(first).GetProperty("state").GetString());
        var second=rooms.Attach(id,friend.Ticket,"scholar")!;

        rooms.Tick();
        Assert.True(rooms.Offer(second,new VerticalIntent(1,0,0,false)));
        rooms.Tick();

        var hostFrame=Frame(first);var friendFrame=Frame(second);
        Assert.Equal(("running","running"),(hostFrame.GetProperty("state").GetString(),friendFrame.GetProperty("state").GetString()));
        Assert.NotEqual(hostFrame.GetProperty("self").GetProperty("entityId").GetInt32(),
            friendFrame.GetProperty("self").GetProperty("entityId").GetInt32());
        Assert.Equal(1,friendFrame.GetProperty("self").GetProperty("ack").GetInt32());
        Assert.Equal(0,hostFrame.GetProperty("self").GetProperty("ack").GetInt32());
        Assert.Equal(hostFrame.GetProperty("tick").GetInt32(),friendFrame.GetProperty("tick").GetInt32());
        // Neither frame says who is a person.
        Assert.False(friendFrame.TryGetProperty("members",out _));
    }

    [Fact]
    public void TheComputerTakesOverForSomeoneWhoDropsAndForSomeoneWhoNeverArrives()
    {
        var (rooms,host,friend,time,_)=Pair();
        Assert.True(rooms.Start(host.Ticket));
        var id=rooms.View(host.Ticket)!.MatchId!.Value;
        var first=rooms.Attach(id,host.Ticket,"noble")!;
        rooms.Tick();
        time.Advance(TimeSpan.FromSeconds(11));
        rooms.View(host.Ticket);
        rooms.Tick();rooms.Tick();
        Assert.Equal("running",Frame(first).GetProperty("state").GetString());
        Assert.Null(rooms.Attach(id,friend.Ticket,"scholar"));

        var (others,boss,guest,_,_)=Pair();
        Assert.True(others.Start(boss.Ticket));
        var match=others.View(boss.Ticket)!.MatchId!.Value;
        var stays=others.Attach(match,boss.Ticket,"noble")!;
        var leaves=others.Attach(match,guest.Ticket,"scholar")!;
        others.Tick();
        Assert.True(others.Offer(leaves,new VerticalIntent(1,0,0,false)));
        others.Tick();
        others.Detach(leaves);
        Assert.False(others.Offer(leaves,new VerticalIntent(2,0,0,false)));
        for(int i=0;i<300;i++)others.Tick();
        Assert.Equal("running",Frame(stays).GetProperty("state").GetString());
        Assert.True(others.View(boss.Ticket)!.Playing);
    }

    [Fact]
    public void AFinishedMatchIsSavedForEveryPlayerAndTheRoomCanPlayAgain()
    {
        var (rooms,host,friend,_,reports)=Pair();
        Assert.True(rooms.Start(host.Ticket));
        var id=rooms.View(host.Ticket)!.MatchId!.Value;
        var first=rooms.Attach(id,host.Ticket,"noble")!;
        var second=rooms.Attach(id,friend.Ticket,"scholar")!;
        Assert.Null(rooms.Result(id,host.Ticket));

        for(int i=0;i<14402;i++)rooms.Tick();

        Assert.Equal("finished",Frame(second).GetProperty("state").GetString());
        Assert.Equal(new[]{HostGrant,FriendGrant},reports.Select(r=>r.Grant));
        Assert.All(reports,r=>Assert.Equal((id,"contract"),(r.MatchId,r.Mode)));
        var result=rooms.Result(id,friend.Ticket)!;
        Assert.Equal(2,result.You);
        Assert.Equal(new[]{false,false,true,true},result.Scores.Select(s=>s.Bot));
        Assert.Equal(new string?[]{"marco","lucia",null,null},result.Scores.Select(s=>s.Name));
        Assert.Null(rooms.Result(id,new string('f',64)));
        rooms.Detach(first);rooms.Detach(second);
        Assert.False(rooms.View(host.Ticket)!.Playing);
        Assert.True(rooms.Start(host.Ticket));
        Assert.NotEqual(id,rooms.View(host.Ticket)!.MatchId);
    }

    [Theory]
    [InlineData("deathmatch",1500)]
    [InlineData("contract",1500)]
    [InlineData("wanted",1500)]
    [InlineData("assassinate",1500)]
    [InlineData("manhunt",14400)]
    public void EverySeatReceivesFramesTheGameAccepts(string mode,int ticks)
    {
        var (rooms,host,friend,_,_)=Pair();
        Assert.True(rooms.Configure(host.Ticket,"noble",Settings with{Mode=mode}));
        Assert.True(rooms.Start(host.Ticket));
        var id=rooms.View(host.Ticket)!.MatchId!.Value;
        var seats=new[]{rooms.Attach(id,host.Ticket,"noble")!,rooms.Attach(id,friend.Ticket,"scholar")!};
        var contracts=new[]{new NativeFrameContract(),new NativeFrameContract()};
        rooms.Tick();
        foreach(var seat in seats)Assert.True(seat.Frames.TryRead(out _));
        while(seats[0].Frames.TryRead(out _)){}
        while(seats[1].Frames.TryRead(out _)){}
        var read=new int[2];
        for(int tick=1;tick<=ticks;tick++)
        {
            // The friend walks about; the host stands.
            rooms.Offer(seats[1],new VerticalIntent(tick,(tick/90%3)-1,1,tick%200<100));
            rooms.Tick();
            for(int i=0;i<2;i++)
                while(seats[i].Frames.TryRead(out var frame))
                {Assert.Null(contracts[i].Refusal(frame,tick));read[i]++;}
        }
        // A match that stopped early would have checked nothing.
        Assert.Equal(new[]{ticks,ticks},read);
    }

    [Fact]
    public void AForgottenRoomCloses()
    {
        var (rooms,host,friend,time,reports)=Pair();
        time.Advance(TimeSpan.FromSeconds(20));
        Assert.NotNull(rooms.View(friend.Ticket));
        time.Advance(TimeSpan.FromSeconds(20));
        rooms.Tick();
        // The host went silent; the friend is the host now.
        var view=rooms.View(friend.Ticket)!;
        Assert.True(view.Host);
        Assert.Single(view.Members);
        Assert.Null(rooms.View(host.Ticket));
        Assert.True(rooms.Leave(friend.Ticket));
        Assert.Null(rooms.Join(host.Code,"noble",null,""));
        Assert.Empty(reports);
    }
}
