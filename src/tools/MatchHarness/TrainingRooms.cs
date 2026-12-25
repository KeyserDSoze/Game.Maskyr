using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record RoomSettings(string Mode,string Difficulty,int Palette);
internal sealed record RoomMember(string Name,string Character,bool Host,bool You);
internal sealed record RoomView(string Code,string Mode,string Difficulty,int Palette,bool Playing,Guid? MatchId,bool Host,RoomMember[] Members);
internal sealed record RoomTicket(string Code,string Ticket);
// One player's connection to a running match: only the frames of their own seat.
internal sealed record RoomSeat(Guid MatchId,int Slot,ChannelReader<byte[]> Frames);

// Rooms a host shares with friends by an invite code. The computer fills the empty seats.
internal sealed class TrainingRooms(TimeProvider clock,Action<TrainingReport> report)
{
    private const int MaximumRooms=8,Seats=4,MaximumRefusals=30;
    // No look-alike characters: the code is read aloud and typed by hand.
    private const string Alphabet="ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private static readonly TimeSpan Silence=TimeSpan.FromSeconds(30),Arrival=TimeSpan.FromSeconds(10),Minute=TimeSpan.FromMinutes(1);
    private sealed class Member(string ticket,string character,string? grant,string name)
    {
        internal readonly string Ticket=ticket,Name=name;
        internal readonly string? Grant=grant;
        internal string Character=character;
        internal long Seen;
    }
    private sealed class Match(SoloTrainingSession session,string[] tickets,long since)
    {
        internal readonly SoloTrainingSession Session=session;
        internal readonly string[] Tickets=tickets;
        internal readonly Channel<byte[]>?[] Frames=new Channel<byte[]>?[Seats];
        internal readonly bool[] Gone=new bool[Seats];
        internal readonly long Since=since;
        internal bool Running,Over;
    }
    private sealed class Room(string code,RoomSettings settings)
    {
        internal readonly string Code=code;
        internal readonly List<Member> Members=[];
        internal RoomSettings Settings=settings;
        internal Match? Match;
        internal bool Playing=>Match is {Over:false};
    }
    private readonly object gate=new();
    private readonly List<Room> rooms=[];
    private long refusedSince;
    private int refused;

    internal RoomTicket? Create(string character,RoomSettings settings,string? grant,string name)
    {
        if(!Player(character,grant,name)||!Valid(settings))return null;
        lock(gate)
        {
            Prune();
            if(rooms.Count>=MaximumRooms)return null;
            string code;
            do code=RandomNumberGenerator.GetString(Alphabet,6);while(rooms.Any(r=>r.Code==code));
            var room=new Room(code,settings);
            rooms.Add(room);
            return new RoomTicket(code,Add(room,character,grant,name));
        }
    }
    internal RoomTicket? Join(string code,string character,string? grant,string name)
    {
        if(!Player(character,grant,name))return null;
        lock(gate)
        {
            Prune();
            if(clock.GetElapsedTime(refusedSince)>=Minute){refusedSince=clock.GetTimestamp();refused=0;}
            if(refused>=MaximumRefusals)return null;
            var room=rooms.FirstOrDefault(r=>string.Equals(r.Code,code,StringComparison.OrdinalIgnoreCase));
            // Guessing codes is slowed down; a full or busy room is not a guess.
            if(room is null){refused++;return null;}
            if(room.Playing||room.Members.Count>=Seats)return null;
            return new RoomTicket(room.Code,Add(room,character,grant,name));
        }
    }
    // What a member has selected now. Only the host's choice of match counts.
    internal bool Configure(string ticket,string character,RoomSettings settings)
    {
        lock(gate)
        {
            if(Find(ticket) is not var (room,member)||!Player(character,null,"")||!Valid(settings))return false;
            member.Character=character;
            if(room.Members[0]==member)room.Settings=settings;
            return true;
        }
    }
    internal RoomView? View(string ticket)
    {
        lock(gate)
        {
            Prune();
            if(Find(ticket) is not var (room,member))return null;
            member.Seen=clock.GetTimestamp();
            return new RoomView(room.Code,room.Settings.Mode,room.Settings.Difficulty,room.Settings.Palette,room.Playing,
                room.Playing?room.Match!.Session.MatchId:null,room.Members[0]==member,
                room.Members.Select((m,i)=>new RoomMember(m.Name,m.Character,i==0,m==member)).ToArray());
        }
    }
    internal bool Start(string ticket)
    {
        lock(gate)
        {
            Prune();
            if(Find(ticket) is not var (room,member)||room.Members[0]!=member||room.Playing)return false;
            TrainingBotPolicy.TryParse(room.Settings.Difficulty,out var difficulty);
            var people=room.Members.Select(m=>new TrainingSeat(m.Ticket,m.Character,m.Grant,m.Name)).ToArray();
            var session=new SoloTrainingSession(Guid.NewGuid(),people,RandomNumberGenerator.GetInt32(int.MaxValue),
                room.Settings.Palette,difficulty,room.Settings.Mode);
            room.Match=new Match(session,people.Select(p=>p.Key).ToArray(),clock.GetTimestamp());
            return true;
        }
    }
    internal bool Leave(string ticket)
    {
        lock(gate)
        {
            if(Find(ticket) is not var (room,member))return false;
            Remove(room,member);
            return true;
        }
    }
    internal bool Knows(Guid matchId){lock(gate)return ById(matchId) is not null;}
    internal RoomSeat? Attach(Guid matchId,string ticket,string? character)
    {
        lock(gate)
        {
            if(ById(matchId) is not {Over:false} match)return null;
            int index=Array.IndexOf(match.Tickets,ticket);
            if(index<0||match.Frames[index] is not null||match.Gone[index]||
               (character is not null&&character!=LookOf(match,index))||!match.Session.TrySit(matchId,ticket,out int slot))return null;
            var frames=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(4)
            {FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,SingleWriter=false});
            match.Frames[index]=frames;
            frames.Writer.TryWrite(match.Running?match.Session.Initial(slot):Waiting(match.Session.Mode));
            return new RoomSeat(matchId,slot,frames.Reader);
        }
    }
    internal bool Offer(RoomSeat seat,VerticalIntent intent)
    {
        lock(gate)return ById(seat.MatchId) is {Over:false,Running:true} match&&Holds(match,seat)&&match.Session.Offer(seat.Slot,intent);
    }
    internal void Detach(RoomSeat seat)
    {
        lock(gate)
        {
            if(ById(seat.MatchId) is not { } match||!Holds(match,seat))return;
            match.Frames[seat.Slot-1]!.Writer.TryComplete();
            match.Frames[seat.Slot-1]=null;
            if(!match.Over)Drop(match,seat.Slot-1);
        }
    }
    internal SoloResult? Result(Guid matchId,string ticket)
    {
        lock(gate)return ById(matchId)?.Session.Result(ticket);
    }
    internal void Tick()
    {
        lock(gate)
        {
            Prune();
            foreach(var room in rooms)
            {
                if(room.Match is not {Over:false} match)continue;
                try{Advance(room,match);}
                // One broken match must not stop the clock for the other rooms.
                catch(Exception e){Console.Error.WriteLine($"Room match {match.Session.MatchId} stopped: {e}");Close(match);}
            }
        }
    }
    internal async Task RunAsync(CancellationToken ct)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1d/30));
        try{while(await timer.WaitForNextTickAsync(ct))Tick();}
        catch(OperationCanceledException){}
    }

    private void Advance(Room room,Match match)
    {
        int humans=match.Session.Humans;
        if(!match.Running)
        {
            bool waiting=Enumerable.Range(0,humans).Any(i=>match.Frames[i] is null&&!match.Gone[i]);
            if(waiting&&clock.GetElapsedTime(match.Since)<Arrival)return;
            for(int i=0;i<humans;i++)if(match.Frames[i] is null&&!match.Gone[i])Drop(match,i);
            if(match.Over)return;
            match.Running=true;
            for(int i=0;i<humans;i++)match.Frames[i]?.Writer.TryWrite(match.Session.Initial(i+1));
            return;
        }
        match.Session.Step();
        for(int i=0;i<humans;i++)match.Frames[i]?.Writer.TryWrite(match.Session.Initial(i+1));
        if(!match.Session.Finished)return;
        for(int slot=1;slot<=humans;slot++)if(match.Session.Report(slot) is { } finished)report(finished);
        Close(match);
        // Everyone gets time to read the result before the room thinks they left.
        foreach(var member in room.Members)member.Seen=clock.GetTimestamp();
    }
    private static void Drop(Match match,int index)
    {
        match.Gone[index]=true;
        match.Session.HandToComputer(index+1);
        // A match nobody is left in ends without a result.
        if(Enumerable.Range(0,match.Session.Humans).All(i=>match.Gone[i]))Close(match);
    }
    private static void Close(Match match)
    {
        match.Over=true;
        foreach(var frames in match.Frames)frames?.Writer.TryComplete();
    }
    private void Prune()
    {
        foreach(var room in rooms.ToArray())
            foreach(var member in room.Members.ToArray())
            {
                int index=room.Playing?Array.IndexOf(room.Match!.Tickets,member.Ticket):-1;
                bool connected=index>=0&&room.Match!.Frames[index] is not null;
                if(!connected&&clock.GetElapsedTime(member.Seen)>Silence)Remove(room,member);
            }
    }
    private void Remove(Room room,Member member)
    {
        room.Members.Remove(member);
        if(room.Members.Count>0)return;
        if(room.Match is { } match)Close(match);
        rooms.Remove(room);
    }
    private string Add(Room room,string character,string? grant,string name)
    {
        var ticket=Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        room.Members.Add(new Member(ticket,character,grant,name){Seen=clock.GetTimestamp()});
        return ticket;
    }
    private (Room,Member)? Find(string ticket)
    {
        var offered=Encoding.UTF8.GetBytes(ticket);
        foreach(var room in rooms)
            foreach(var member in room.Members)
                if(CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(member.Ticket),offered))return (room,member);
        return null;
    }
    private Match? ById(Guid matchId)=>rooms.Select(r=>r.Match).FirstOrDefault(m=>m?.Session.MatchId==matchId);
    private static bool Holds(Match match,RoomSeat seat)=>match.Frames[seat.Slot-1]?.Reader==seat.Frames;
    // The look a seat was given when the match started.
    private static string LookOf(Match match,int index)=>match.Session.Look(index+1);
    private static bool Player(string? character,string? grant,string? name)=>
        VerticalAvatarCatalog.Resolve(8,"social-v2",character,null)>=0&&TrainingDirectory.ValidGrant(grant)&&
        name is {Length:<=20}&&name.All(c=>char.IsAsciiLetterOrDigit(c)||c is '_' or '.' or '-');
    private static bool Valid(RoomSettings settings)=>SoloTrainingSession.Offers(settings.Mode)&&
        TrainingBotPolicy.TryParse(settings.Difficulty,out _)&&settings.Palette is 4 or 6 or 8;
    private static byte[] Waiting(string mode)=>JsonSerializer.SerializeToUtf8Bytes(new{version=2,map=VerticalDistrict.IdPiazza,mode,
        tick=0,remainingMs=480000,state="waiting",entities=Array.Empty<object>(),self=(object?)null});
}
