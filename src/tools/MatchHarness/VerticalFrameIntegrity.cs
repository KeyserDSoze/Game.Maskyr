using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Validate all recipients before publishing any part of a worker frame.
internal sealed class VerticalFrameIntegrity(string mode,int catalogSize=4,int appearanceLimit=6)
{
    // Four players and the district's civilians, shopkeepers included.
    internal static readonly int BodyCount=LiveDistrict.Current.Roster.Civilians.Length+4;
    private static readonly SpatialBounds Bounds=LiveDistrict.Current.Map.Bounds;
    private int tick=-1;
    private int[] ids=[],appearances=[],owners=[],acks=[];
    internal void Accept(VerticalRoomFrame frame)
    {
        if(frame.Tick!=tick+1||frame.Tick>14400||frame.Frames.Length!=4)
            throw new InvalidDataException("Invalid vertical frame sequence.");
        int[] nextIds=[],nextAppearances=[],nextOwners=new int[4],nextAcks=new int[4];
        string? common=null,commonCues=null,commonMovables=null,commonWindows=null,commonDoors=null,commonCity=null,commonMoves=null;
        for(int slot=0;slot<4;slot++)
        {
            if(frame.Frames[slot].Length is <1 or >131072)throw new InvalidDataException("Invalid frame size.");
            using var doc=JsonDocument.Parse(frame.Frames[slot],new JsonDocumentOptions{MaxDepth=8});
            var root=doc.RootElement;
            if(root.EnumerateObject().Count()!=8+(root.TryGetProperty("stairCues",out var cues)?1:0)+(root.TryGetProperty("movables",out var movables)?1:0)+(root.TryGetProperty("openWindows",out var openWindows)?1:0)+(root.TryGetProperty("openDoors",out var openDoors)?1:0)+(root.TryGetProperty("city",out var city)?1:0)+(root.TryGetProperty("moves",out var moves)?1:0)||root.GetProperty("version").GetInt32()!=2||
                root.GetProperty("map").GetString()!=VerticalDistrict.IdPiazza||root.GetProperty("mode").GetString()!=mode||
                root.GetProperty("tick").GetInt32()!=frame.Tick||root.GetProperty("remainingMs").GetInt64()!=480000L-frame.Tick*1000L/30||
                root.GetProperty("state").GetString()!=(frame.Tick==14400?"finished":"running"))
                throw new InvalidDataException("Invalid frame header.");
            string cueText=cues.ValueKind==JsonValueKind.Undefined?"":cues.GetRawText();
            if(slot==0)commonCues=cueText;
            else if(commonCues!=cueText)throw new InvalidDataException("Stair cues differ by recipient.");
            string windowText=openWindows.ValueKind==JsonValueKind.Undefined?"":openWindows.GetRawText();
            if(slot==0)commonWindows=windowText;
            else if(commonWindows!=windowText)throw new InvalidDataException("Windows differ by recipient.");
            if(openWindows.ValueKind!=JsonValueKind.Undefined)
            {
                if(openWindows.ValueKind!=JsonValueKind.Array||openWindows.GetArrayLength()>256)throw new InvalidDataException("Invalid window state.");
                int last=0;
                foreach(var item in openWindows.EnumerateArray())
                {int id=item.GetInt32();if(id<=last||id>256)throw new InvalidDataException("Invalid window id.");last=id;}
            }
            string doorText=openDoors.ValueKind==JsonValueKind.Undefined?"":openDoors.GetRawText();
            if(slot==0)commonDoors=doorText;
            else if(commonDoors!=doorText)throw new InvalidDataException("Doors differ by recipient.");
            if(openDoors.ValueKind!=JsonValueKind.Undefined)
            {
                if(openDoors.ValueKind!=JsonValueKind.Array||openDoors.GetArrayLength()>64)throw new InvalidDataException("Invalid door state.");
                int last=0;
                foreach(var item in openDoors.EnumerateArray())
                {int id=item.GetInt32();if(id<=last||id>64)throw new InvalidDataException("Invalid door id.");last=id;}
            }
            string cityText=city.ValueKind==JsonValueKind.Undefined?"":city.GetRawText();
            if(slot==0)commonCity=cityText;
            else if(commonCity!=cityText)throw new InvalidDataException("City events differ by recipient.");
            if(city.ValueKind!=JsonValueKind.Undefined&&!CityValid(city,frame.Tick))throw new InvalidDataException("Invalid city event.");
            string movableText=movables.ValueKind==JsonValueKind.Undefined?"":movables.GetRawText();
            if(slot==0)commonMovables=movableText;
            else if(commonMovables!=movableText)throw new InvalidDataException("Movables differ by recipient.");
            var entities=root.GetProperty("entities");
            var list=entities.EnumerateArray().ToArray();
            if(list.Length!=BodyCount)throw new InvalidDataException("Invalid body count.");
            if(slot==0)
            {
                common=entities.GetRawText();
                nextIds=list.Select(b=>b.GetProperty("entityId").GetInt32()).ToArray();
                nextAppearances=list.Select(b=>b.GetProperty("appearance").GetInt32()).ToArray();
                if(nextIds.Any(id=>id<=0)||!nextIds.SequenceEqual(nextIds.Distinct().OrderBy(i=>i))||
                    nextAppearances.Any(a=>!VerticalAvatarCatalog.ValidIndex(a,catalogSize)&&!VerticalAvatarCatalog.IsRoleLook(a))||
                    nextAppearances.Where(a=>!VerticalAvatarCatalog.IsRoleLook(a)).Distinct().Count()!=Math.Min(catalogSize,appearanceLimit))throw new InvalidDataException("Invalid public roster.");
                if(tick>=0&&(!ids.SequenceEqual(nextIds)||!appearances.SequenceEqual(nextAppearances)))
                    throw new InvalidDataException("Changed public roster.");
                foreach(var b in list)
                {
                    if(b.EnumerateObject().Count()!=12||!b.TryGetProperty("motion",out _)||
                       !b.TryGetProperty("windup",out _)||!b.TryGetProperty("staggered",out _)||
                       !b.TryGetProperty("visible",out _)||!b.TryGetProperty("speed",out _)||
                       !b.TryGetProperty("facingX",out _)||!b.TryGetProperty("facingZ",out _))
                        throw new InvalidDataException("Invalid public schema.");
                    if(!Inside(b))
                        throw new InvalidDataException("Invalid position.");
                }
            }
            else if(common!=entities.GetRawText())throw new InvalidDataException("Public projection differs by recipient.");
            string moveText=moves.ValueKind==JsonValueKind.Undefined?"":moves.GetRawText();
            if(slot==0)commonMoves=moveText;
            else if(commonMoves!=moveText)throw new InvalidDataException("Moves differ by recipient.");
            if(moves.ValueKind!=JsonValueKind.Undefined&&!MovesValid(moves,nextIds))throw new InvalidDataException("Invalid moves.");
            if(cues.ValueKind!=JsonValueKind.Undefined)
            {
                if(cues.ValueKind!=JsonValueKind.Array||cues.GetArrayLength()>304*4)throw new InvalidDataException("Invalid stair cues.");
                var seenCues=new HashSet<(int,string?)>();
                foreach(var cue in cues.EnumerateArray())
                {
                    string? kind=cue.GetProperty("kind").GetString();
                    if(cue.EnumerateObject().Count()!=4||!nextIds.Contains(cue.GetProperty("entityId").GetInt32())||
                       !seenCues.Add((cue.GetProperty("entityId").GetInt32(),kind))||
                       kind is not ("request" or "brush" or "complaint" or "lean")||
                       cue.GetProperty("side").GetInt32() is not (-1 or 1)||
                       cue.GetProperty("until").GetInt32()<=frame.Tick||cue.GetProperty("until").GetInt32()>frame.Tick+55)
                        throw new InvalidDataException("Invalid stair cue.");
                }
            }
            if(movables.ValueKind!=JsonValueKind.Undefined)
            {
                if(movables.ValueKind!=JsonValueKind.Array||movables.GetArrayLength()>64)throw new InvalidDataException("Invalid movables.");
                var seen=new HashSet<int>();
                foreach(var m in movables.EnumerateArray())
                {
                    int id=m.GetProperty("id").GetInt32(),holder=m.GetProperty("holder").GetInt32();
                    string? kind=m.GetProperty("kind").GetString(),state=m.GetProperty("state").GetString();
                    if(m.EnumerateObject().Count()!=7||id<=0||id>100000||!seen.Add(id)||
                       kind is not ("crate" or "barrel" or "jug" or "basket")||
                       state is not ("resting" or "carried" or "flying" or "broken")||
                       (state=="carried"?!nextIds.Contains(holder):holder!=0)||
                       !Inside(m))
                        throw new InvalidDataException("Invalid movable state.");
                }
            }
            var self=root.GetProperty("self");
            bool hasRadar=self.TryGetProperty("radar",out var radar);
            if(self.EnumerateObject().Count()!=13+(self.TryGetProperty("household",out _)?1:0)+(self.TryGetProperty("protectedUntilTick",out _)?1:0)+(hasRadar?1:0))throw new InvalidDataException("Invalid private schema.");
            if(hasRadar)
            {
                int sector=radar.GetProperty("sector").GetInt32(),band=radar.GetProperty("band").GetInt32();
                if(radar.EnumerateObject().Count()!=2||!self.GetProperty("alive").GetBoolean()||
                   sector is < -1 or >11||band is <0 or >3||(sector<0)!=(band==3))throw new InvalidDataException("Invalid private radar.");
            }
            if(self.TryGetProperty("protectedUntilTick",out var protection)&&
               (protection.GetInt32()<=frame.Tick||protection.GetInt32()>frame.Tick+ContextualCombat.ProtectionTicks||
                !self.GetProperty("alive").GetBoolean()))throw new InvalidDataException("Invalid private protection.");
            if(self.TryGetProperty("household",out var household)&&household.GetString() is not ("request" or "invited" or "restricted"))
                throw new InvalidDataException("Invalid private household hint.");
            _ = self.GetProperty("social").GetBoolean();
            int targetAppearance=self.GetProperty("targetAppearance").GetInt32();
            if(targetAppearance!=-1&&!VerticalAvatarCatalog.ValidIndex(targetAppearance,catalogSize))throw new InvalidDataException("Invalid target appearance.");
            int owner=self.GetProperty("entityId").GetInt32(),ack=self.GetProperty("ack").GetInt32();
            nextOwners[slot]=owner;nextAcks[slot]=ack;
            int index=Array.IndexOf(nextIds,owner);
            if(index<0||ack<0||(tick<0&&ack!=0)||(tick>=0&&(owner!=owners[slot]||ack<acks[slot])))
                throw new InvalidDataException("Invalid private continuity.");
            var body=list[index];
            foreach(string axis in new[]{"x","z","height"})
                if(body.GetProperty(axis).GetSingle()!=self.GetProperty(axis).GetSingle())throw new InvalidDataException("Private pose differs.");
            if(body.GetProperty("visible").GetBoolean()!=self.GetProperty("alive").GetBoolean())
                throw new InvalidDataException("Private visibility differs.");
        }
        if(nextOwners.Distinct().Count()!=4)throw new InvalidDataException("Duplicate private owner.");
        if(tick<0)
        {
            if(nextOwners.Any(o=>VerticalAvatarCatalog.IsRoleLook(nextAppearances[Array.IndexOf(nextIds,o)])))
                throw new InvalidDataException("Invalid participant appearance.");
            // Only the looks players can wear are shared out evenly among the townsfolk.
            var civilianCounts=nextIds.Select((id,i)=>(id,appearance:nextAppearances[i]))
                .Where(p=>!nextOwners.Contains(p.id)&&!VerticalAvatarCatalog.IsRoleLook(p.appearance))
                .GroupBy(p=>p.appearance).Select(g=>g.Count()).ToArray();
            if(civilianCounts.Length!=nextAppearances.Where(a=>!VerticalAvatarCatalog.IsRoleLook(a)).Distinct().Count()||
               civilianCounts.Max()-civilianCounts.Min()>1)
                throw new InvalidDataException("Unbalanced civilian appearances.");
        }
        tick=frame.Tick;ids=nextIds;appearances=nextAppearances;owners=nextOwners;acks=nextAcks;
    }
    // What is happening in the city: a known kind, begun by now, a line of its kind and a place on the map.
    internal static bool CityValid(JsonElement city,int tick)
    {
        if(city.ValueKind!=JsonValueKind.Object||city.EnumerateObject().Count()!=5)return false;
        string? kind=city.GetProperty("kind").GetString();
        int since=city.GetProperty("since").GetInt32(),line=city.GetProperty("line").GetInt32();
        float x=city.GetProperty("x").GetSingle(),z=city.GetProperty("z").GetSingle();
        return VerticalCityProgram.Known(kind)&&since>=0&&since<=tick&&line>=-1&&line<VerticalCityProgram.LineCount(kind!)&&
            x>=Bounds.MinX&&x<=Bounds.MaxX&&z>=Bounds.MinZ&&z<=Bounds.MaxZ;
    }
    // Movements on walls: a known kind by a body of the roster, between two places on the map.
    internal static bool MovesValid(JsonElement moves,int[] ids)
    {
        if(moves.ValueKind!=JsonValueKind.Array||moves.GetArrayLength()>ids.Length)return false;
        int last=0;
        foreach(var move in moves.EnumerateArray())
        {
            if(move.ValueKind!=JsonValueKind.Object||move.EnumerateObject().Count()!=6)return false;
            int id=move.GetProperty("entityId").GetInt32(),tick=move.GetProperty("tick").GetInt32(),ticks=move.GetProperty("ticks").GetInt32();
            if(id<=last||Array.IndexOf(ids,id)<0||ticks is <1 or >MoveTicks||tick<0||tick>=ticks||
               !MoveKinds.Contains(move.GetProperty("kind").GetString()))return false;
            foreach(string end in new[]{"from","to"})
            {
                var point=move.GetProperty(end);
                if(point.EnumerateObject().Count()!=3||!Inside(point))return false;
            }
            last=id;
        }
        return true;
    }
    // The longest is a slow shuffle round a corner.
    private const int MoveTicks=120;
    private static readonly string?[] MoveKinds=Enum.GetNames<EdgeMoveKind>().Select(n=>n.ToLowerInvariant()).ToArray();
    private static bool Inside(JsonElement item)
    {
        float x=item.GetProperty("x").GetSingle(),z=item.GetProperty("z").GetSingle(),h=item.GetProperty("height").GetSingle();
        return x>=Bounds.MinX&&x<=Bounds.MaxX&&z>=Bounds.MinZ&&z<=Bounds.MaxZ&&h>=Bounds.MinHeight&&h<=Bounds.MaxHeight;
    }
}
