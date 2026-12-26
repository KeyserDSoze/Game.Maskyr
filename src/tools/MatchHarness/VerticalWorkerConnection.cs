using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Dedicated local study transport; never selected by the v1 factory.
internal sealed class VerticalWorkerConnection:IDisposable
{
    private readonly Process process;
    private readonly TcpClient socket;
    private readonly int catalogSize;
    private readonly NetworkStream stream;
    private readonly VerticalMailbox mailbox=new();
    private readonly SemaphoreSlim gate=new(1,1);
    private int closed;
    private JsonElement frame;
    private int tick;
    private int[] ownIds=Array.Empty<int>();
    private int[] entityIds=Array.Empty<int>();
    private int[] appearances=Array.Empty<int>();
    private VerticalWorkerConnection(Process process,TcpClient socket,int catalogSize)
    {this.process=process;this.socket=socket;this.catalogSize=catalogSize;stream=socket.GetStream();}
    internal static async Task<VerticalWorkerConnection> StartAsync(string executable,string library,string project,string mode,int seed,CancellationToken ct,int[]? selected=null,int appearanceLimit=6,int catalogSize=4)
    {
        if(!OperatingSystem.IsWindows()||!Environment.Is64BitProcess)throw new PlatformNotSupportedException("Native study requires Win64.");
        if(!PracticeModeCatalog.Supports(mode)||!File.Exists(executable)||!File.Exists(library)||!File.Exists(project))
            throw new ArgumentException("Invalid vertical configuration.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var listener=new TcpListener(IPAddress.Loopback,0);
        Process? child=null;TcpClient? peer=null;
        try
        {
            listener.Start(1);
            string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var info=new ProcessStartInfo(Path.GetFullPath(executable)){UseShellExecute=false,CreateNoWindow=true};
            info.ArgumentList.Add("--vertical-worker");info.ArgumentList.Add(mode);
            info.ArgumentList.Add(seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach(var name in info.Environment.Keys.ToArray())
                if(name.Contains("KEY",StringComparison.OrdinalIgnoreCase)||name.Contains("TOKEN",StringComparison.OrdinalIgnoreCase)||
                   name.Contains("PASSWORD",StringComparison.OrdinalIgnoreCase)||name.Contains("CONNECTIONSTRING",StringComparison.OrdinalIgnoreCase))
                    info.Environment.Remove(name);
            var choices=selected??Enumerable.Range(0,4).ToArray();
            if(choices.Length!=4||choices.Any(i=>!VerticalAvatarCatalog.ValidIndex(i,catalogSize))||appearanceLimit is not (4 or 6 or 8))throw new ArgumentException("Invalid worker palette.");
            info.Environment["MASKYR_VERTICAL_CATALOG_SIZE"]=catalogSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
            info.Environment["MASKYR_VERTICAL_APPEARANCES"]=string.Join(",",choices);
            info.Environment["MASKYR_VERTICAL_APPEARANCE_LIMIT"]=appearanceLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
            info.Environment["MASKYR_SCENE_KEY"]=secret;
            info.Environment["MASKYR_SCENE_PORT"]=((IPEndPoint)listener.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            info.Environment["MASKYR_UNREAL_LIBRARY"]=Path.GetFullPath(library);
            info.Environment["MASKYR_UNREAL_PROJECT"]=Path.GetFullPath(project);
            child=Process.Start(info)??throw new InvalidOperationException("Worker launch failed.");
            peer=await listener.AcceptTcpClientAsync(timeout.Token);peer.NoDelay=true;
            var connection=new VerticalWorkerConnection(child,peer,catalogSize);
            var hello=await SceneBridgeCodec.ReadPacketAsync(connection.stream,timeout.Token);
            if(!CryptographicOperations.FixedTimeEquals(hello,Encoding.ASCII.GetBytes(secret)))throw new InvalidDataException("Worker authentication failed.");
            connection.Accept(await SceneBridgeCodec.ReadPacketAsync(connection.stream,timeout.Token),0);
            return connection;
        }
        catch{peer?.Dispose();Stop(child);throw;}
        finally{listener.Stop();}
    }
    private void Accept(byte[] bytes,int expected)
    {
        using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=8});
        var root=doc.RootElement;
        if(root.GetProperty("version").GetInt32()!=1||root.GetProperty("tick").GetInt32()!=expected||
           root.GetProperty("remainingMs").GetInt64()!=480000L-(long)expected*1000/30)
            throw new InvalidDataException("Worker clock mismatch.");
        var entities=root.GetProperty("entities").EnumerateArray().ToArray();
        var own=root.GetProperty("own").EnumerateArray().ToArray();
        if(entities.Length!=VerticalFrameIntegrity.BodyCount||own.Length!=4)throw new InvalidDataException("Invalid study roster.");
        var ids=entities.Select(e=>e.GetProperty("EntityId").GetInt32()).ToArray();
        var slots=own.Select(e=>e.GetProperty("EntityId").GetInt32()).ToArray();
        if(ids.Any(i=>i<=0)||ids.Distinct().Count()!=entities.Length||slots.Distinct().Count()!=4||!slots.All(ids.Contains)||
           (expected!=0&&(!ids.SequenceEqual(entityIds)||!slots.SequenceEqual(ownIds))))
            throw new InvalidDataException("Worker identity mismatch.");
        var currentAppearances=entities.Select(e=>e.GetProperty("Appearance").GetInt32()).ToArray();
        if(expected!=0&&!appearances.SequenceEqual(currentAppearances))throw new InvalidDataException("Appearance changed.");
        foreach(var body in entities)
        {
            var pos=body.GetProperty("Position");
            float fx=body.GetProperty("FacingX").GetSingle(),fz=body.GetProperty("FacingZ").GetSingle();
            if(!(Math.Abs(fx*fx+fz*fz-1)<.01f)||body.GetProperty("Motion").GetInt32() is <0 or >4||
               (body.GetProperty("Windup").GetBoolean()&&body.GetProperty("Staggered").GetBoolean())||
               (!body.GetProperty("Visible").GetBoolean()&&(body.GetProperty("Speed").GetSingle()!=0||body.GetProperty("Windup").GetBoolean()||body.GetProperty("Staggered").GetBoolean())))
                throw new InvalidDataException("Invalid body motion.");
            var bounds=LiveDistrict.Current.Map.Bounds;
            float x=pos.GetProperty("X").GetSingle(),z=pos.GetProperty("Z").GetSingle(),height=pos.GetProperty("Height").GetSingle();
            if(!(x>=bounds.MinX&&x<=bounds.MaxX)||!(z>=bounds.MinZ&&z<=bounds.MaxZ)||!(height>=-2&&height<=bounds.MaxHeight)||!(body.GetProperty("Speed").GetSingle() is >=0 and <=32)||
               !VerticalAvatarCatalog.ValidIndex(body.GetProperty("Appearance").GetInt32(),catalogSize)&&
               !VerticalAvatarCatalog.IsRoleLook(body.GetProperty("Appearance").GetInt32()))throw new InvalidDataException("Invalid spatial body.");
        }
        foreach(var p in own)
        {
            if(p.GetProperty("Social").GetBoolean()&&(!p.GetProperty("Alive").GetBoolean()||p.GetProperty("StunnedUntil").GetInt32()>expected))
                throw new InvalidDataException("Invalid social membership.");
            var body=entities.Single(e=>e.GetProperty("EntityId").GetInt32()==p.GetProperty("EntityId").GetInt32());
            var a=p.GetProperty("Position");var b=body.GetProperty("Position");
            foreach(string axis in new[]{"X","Z","Height"})
                if(a.GetProperty(axis).GetSingle()!=b.GetProperty(axis).GetSingle())throw new InvalidDataException("Private pose mismatch.");
            int incoming=p.GetProperty("IncomingUntil").GetInt32(),stun=p.GetProperty("StunnedUntil").GetInt32();
            int protection=p.GetProperty("ProtectedUntil").GetInt32();
            if(protection!=0&&(protection<=expected||protection>expected+ContextualCombat.ProtectionTicks||!p.GetProperty("Alive").GetBoolean()))
                throw new InvalidDataException("Invalid private protection.");
            bool alive=p.GetProperty("Alive").GetBoolean();
            var radar=p.GetProperty("Radar");
            if(radar.ValueKind!=JsonValueKind.Null)
            {
                int sector=radar.GetProperty("Sector").GetInt32(),band=radar.GetProperty("Band").GetInt32();
                if(!alive||sector is < -1 or >11||band is <0 or >3||(sector<0)!=(band==3))
                    throw new InvalidDataException("Invalid private radar.");
            }
            if(alive!=body.GetProperty("Visible").GetBoolean()||body.GetProperty("Staggered").GetBoolean()!=(stun>0)||
               (incoming!=0&&(incoming<=expected||incoming>expected+9))||(stun!=0&&(stun<=expected||stun>expected+150))||
               (!alive&&(incoming!=0||stun!=0))||p.GetProperty("Score").GetInt32() is <-48000 or >72000||
               (p.GetProperty("TargetAppearance").GetInt32() is var target&&target!=-1&&!VerticalAvatarCatalog.ValidIndex(target,catalogSize))||p.GetProperty("Round").GetInt32() is <0 or >2)
                throw new InvalidDataException("Invalid private spatial state.");
            if(expected==0&&(!alive||p.GetProperty("Ack").GetInt32()!=0||p.GetProperty("Score").GetInt32()!=0||incoming!=0||stun!=0))
                throw new InvalidDataException("Invalid initial private state.");
        }
        var doors=root.GetProperty("doors").EnumerateArray().Select(d=>d.GetInt32()).ToArray();
        if(doors.Length>64||doors.Any(d=>d is <1 or >64)||!doors.SequenceEqual(doors.Distinct().OrderBy(d=>d)))
            throw new InvalidDataException("Invalid door state.");
        var moving=root.GetProperty("moves");
        if(moving.GetArrayLength()>ids.Length||moving.EnumerateArray().Any(m=>!ids.Contains(m.GetProperty("EntityId").GetInt32())||
           !Enum.IsDefined((EdgeMoveKind)m.GetProperty("Kind").GetInt32())||m.GetProperty("Ticks").GetInt32() is <1 or >120||
           m.GetProperty("Tick").GetInt32()<0||m.GetProperty("Tick").GetInt32()>=m.GetProperty("Ticks").GetInt32()))
            throw new InvalidDataException("Invalid moves.");
        var city=root.GetProperty("city");
        if(city.ValueKind!=JsonValueKind.Null&&!VerticalFrameIntegrity.CityValid(city,expected))
            throw new InvalidDataException("Invalid city event.");
        mailbox.Observe(own.Select(p=>p.GetProperty("Ack").GetInt32()).ToArray());
        ownIds=slots;entityIds=ids;appearances=currentAppearances;tick=expected;frame=root.Clone();
    }
    internal async Task<JsonElement> StepAsync(VerticalCommand[] commands,int ownSlot,CancellationToken ct)
    {
        if(ownSlot<1||ownSlot>4||commands.Length>4||commands.Any(c=>c.Slot<1||c.Slot>4)||commands.Select(c=>c.Slot).Distinct().Count()!=commands.Length)
            throw new ArgumentException("Invalid study command batch.");
        await gate.WaitAsync(ct);
        try
        {
            ObjectDisposedException.ThrowIf(closed!=0,this);
            if(tick>=14400)throw new InvalidOperationException("Study finished.");
            foreach(var c in commands){if(c.Detach)mailbox.Detach(c.Slot);else mailbox.Offer(c.Slot,c.Intent);}
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await SceneBridgeCodec.WritePacketAsync(stream,VerticalBridge.Encode(mailbox.Take()),timeout.Token);
            Accept(await SceneBridgeCodec.ReadPacketAsync(stream,timeout.Token),tick+1);
            return JsonSerializer.SerializeToElement(new{version=1,tick,remainingMs=frame.GetProperty("remainingMs"),
                entities=frame.GetProperty("entities"),self=frame.GetProperty("own")[ownSlot-1]});
        }
        catch{Dispose();throw;}
        finally{gate.Release();}
    }
    private static SpatialPoint Spot(JsonElement p)=>
        new(p.GetProperty("X").GetSingle(),p.GetProperty("Z").GetSingle(),p.GetProperty("Height").GetSingle());
    internal VerticalRoomFrame Project(string mode)
    {
        if(frame.ValueKind!=JsonValueKind.Object)throw new InvalidOperationException("Missing worker frame.");
        var entities=frame.GetProperty("entities").EnumerateArray().Select(e=>
        {
            var p=e.GetProperty("Position");
            int motion=e.GetProperty("Motion").GetInt32();
            if(motion<0||motion>4)throw new InvalidDataException("Invalid motion.");
            return new{entityId=e.GetProperty("EntityId").GetInt32(),appearance=e.GetProperty("Appearance").GetInt32(),
                x=p.GetProperty("X").GetSingle(),z=p.GetProperty("Z").GetSingle(),height=p.GetProperty("Height").GetSingle(),
                facingX=e.GetProperty("FacingX").GetSingle(),facingZ=e.GetProperty("FacingZ").GetSingle(),speed=e.GetProperty("Speed").GetSingle(),
                visible=e.GetProperty("Visible").GetBoolean(),motion=((TraversalState)motion).ToString().ToLowerInvariant(),
                windup=e.GetProperty("Windup").GetBoolean(),staggered=e.GetProperty("Staggered").GetBoolean()};
        }).ToArray();
        var cues=frame.GetProperty("cues").EnumerateArray().Select(c=>new
        {
            entityId=c.GetProperty("Entity").GetInt32(),
            kind=((StairCueKind)c.GetProperty("Kind").GetInt32()).ToString().ToLowerInvariant(),
            side=c.GetProperty("Side").GetInt32(),until=c.GetProperty("Until").GetInt32()
        }).ToArray();
        var movables=frame.GetProperty("movables").EnumerateArray().Select(m=>
        {
            var p=m.GetProperty("Position");
            return new{id=m.GetProperty("Id").GetInt32(),kind=((MovableKind)m.GetProperty("Kind").GetInt32()).ToString().ToLowerInvariant(),
                state=((MovableState)m.GetProperty("State").GetInt32()).ToString().ToLowerInvariant(),
                x=p.GetProperty("X").GetSingle(),z=p.GetProperty("Z").GetSingle(),height=p.GetProperty("Height").GetSingle(),
                holder=m.GetProperty("Holder").GetInt32()};
        }).ToArray();
        var moves=frame.GetProperty("moves").EnumerateArray().Select(m=>VerticalStudyExport.Move(m.GetProperty("EntityId").GetInt32(),
            (EdgeMoveKind)m.GetProperty("Kind").GetInt32(),Spot(m.GetProperty("From")),Spot(m.GetProperty("To")),
            m.GetProperty("Tick").GetInt32(),m.GetProperty("Ticks").GetInt32())).ToArray();
        var frames=frame.GetProperty("own").EnumerateArray().Select(e=>
        {
            var p=e.GetProperty("Position");
            var self=new Dictionary<string,object>
            {
                ["entityId"]=e.GetProperty("EntityId").GetInt32(),["ack"]=e.GetProperty("Ack").GetInt32(),
                ["score"]=e.GetProperty("Score").GetInt32(),["x"]=p.GetProperty("X").GetSingle(),
                ["z"]=p.GetProperty("Z").GetSingle(),["height"]=p.GetProperty("Height").GetSingle(),
                ["alive"]=e.GetProperty("Alive").GetBoolean(),["incomingUntilTick"]=e.GetProperty("IncomingUntil").GetInt32(),
                ["stunnedUntilTick"]=e.GetProperty("StunnedUntil").GetInt32(),
                ["targetAppearance"]=e.GetProperty("TargetAppearance").GetInt32(),["round"]=e.GetProperty("Round").GetInt32(),
                ["hunter"]=e.GetProperty("Hunter").GetBoolean(),["social"]=e.GetProperty("Social").GetBoolean()
            };
            var household=(PalaceHint)e.GetProperty("Household").GetInt32();
            if(household!=PalaceHint.None)self["household"]=household.ToString().ToLowerInvariant();
            int protection=e.GetProperty("ProtectedUntil").GetInt32();
            if(protection>0)self["protectedUntilTick"]=protection;
            var radar=e.GetProperty("Radar");
            if(radar.ValueKind!=JsonValueKind.Null)
                self["radar"]=new{sector=radar.GetProperty("Sector").GetInt32(),band=radar.GetProperty("Band").GetInt32()};
            var result=new Dictionary<string,object>
            {
                ["version"]=2,["map"]=VerticalDistrict.IdPiazza,["mode"]=mode,["tick"]=tick,
                ["remainingMs"]=frame.GetProperty("remainingMs").GetInt64(),["state"]=tick==14400?"finished":"running",
                ["entities"]=entities,["self"]=self
            };
            if(cues.Length>0)result["stairCues"]=cues;
            if(movables.Length>0)result["movables"]=movables;
            if(frame.GetProperty("doors").GetArrayLength()>0)result["openDoors"]=frame.GetProperty("doors");
            if(moves.Length>0)result["moves"]=moves;
            if(frame.GetProperty("city") is {ValueKind:JsonValueKind.Object} city)
                result["city"]=city;
            return JsonSerializer.SerializeToUtf8Bytes(result);
        }).ToArray();
        return new VerticalRoomFrame(tick,frames);
    }
    public void Dispose()
    {if(Interlocked.Exchange(ref closed,1)!=0)return;socket.Dispose();Stop(process);}
    private static void Stop(Process? child)
    {if(child is null)return;try{if(!child.HasExited)child.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}finally{child.Dispose();}}
}
