using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.Applications.Tests;

// Mirror of FMaskyrVerticalWire::Decode in the Unreal client: a frame it refuses ends the player's match.
// Change both together.
internal sealed class NativeFrameContract
{
    private int lastTick,ownId,ack;
    private string roster="";
    internal string? Refusal(byte[] frame,int highestSent)
    {
        if(frame.Length>131072)return "frame too long";
        using var document=JsonDocument.Parse(frame);
        var root=document.RootElement;
        bool Has(string name)=>root.TryGetProperty(name,out _);
        if(root.EnumerateObject().Count()!=8+(Has("movables")?1:0)+(Has("stairCues")?1:0)+(Has("openWindows")?1:0)+(Has("openDoors")?1:0)+(Has("city")?1:0)+(Has("moves")?1:0))return "root fields";
        int tick=root.GetProperty("tick").GetInt32();
        if(tick is <0 or >14400||tick<lastTick)return "tick";
        if(root.GetProperty("remainingMs").GetInt32()!=480000-tick*1000/30)return "remaining time";
        if(root.GetProperty("state").GetString()!=(tick==14400?"finished":"running"))return "state";
        var self=root.GetProperty("self");
        bool Own(string name)=>self.TryGetProperty(name,out _);
        if(self.EnumerateObject().Count()!=13+(Own("household")?1:0)+(Own("protectedUntilTick")?1:0)+(Own("radar")?1:0))return "self fields";
        int id=self.GetProperty("entityId").GetInt32(),sequence=self.GetProperty("ack").GetInt32();
        if(sequence<0||sequence>highestSent||sequence<ack||ownId!=0&&id!=ownId)return "own identity";
        if(self.GetProperty("score").GetInt32() is < -48000 or >72000)return "score";
        if(!InBounds(self))return "own position";
        bool alive=self.GetProperty("alive").GetBoolean();
        int incoming=self.GetProperty("incomingUntilTick").GetInt32(),stunned=self.GetProperty("stunnedUntilTick").GetInt32();
        if(incoming!=0&&(incoming<=tick||incoming>tick+9)||stunned!=0&&(stunned<=tick||stunned>tick+150)||
           !alive&&(incoming!=0||stunned!=0))return "own timers";
        if(self.GetProperty("targetAppearance").GetInt32() is < -1 or >7)return "target";
        if(Own("protectedUntilTick")&&(!alive||self.GetProperty("protectedUntilTick").GetInt32()-tick is <1 or >60))return "protection";
        if(Own("household")&&self.GetProperty("household").GetString() is not ("request" or "invited" or "restricted"))return "household";
        if(Own("radar"))
        {
            var radar=self.GetProperty("radar");
            int sector=radar.GetProperty("sector").GetInt32(),band=radar.GetProperty("band").GetInt32();
            if(radar.EnumerateObject().Count()!=2||!alive||sector is < -1 or >11||band is <0 or >3||(sector<0)!=(band==3))return "radar";
        }

        var entities=root.GetProperty("entities").EnumerateArray().ToArray();
        if(entities.Length is <4 or >304)return "entity count";
        var ids=new HashSet<int>();int last=0;bool found=false;var cast=new System.Text.StringBuilder();
        foreach(var body in entities)
        {
            if(body.EnumerateObject().Count()!=12)return "body fields";
            int entity=body.GetProperty("entityId").GetInt32();
            if(entity<=last)return "body order";
            ids.Add(entity);last=entity;
            int appearance=body.GetProperty("appearance").GetInt32();
            // Eight player looks, then the five worn by townsfolk with a fixed role.
            if(appearance is <0 or >12)return "appearance";
            cast.Append(entity).Append(':').Append(appearance).Append(';');
            var motion=body.GetProperty("motion").GetString();
            if(!InBounds(body))return $"position of {motion} body";
            double x=body.GetProperty("facingX").GetDouble(),z=body.GetProperty("facingZ").GetDouble();
            if(Math.Abs(x*x+z*z-1)>=.01)return $"facing ({x},{z}) of {motion} body";
            double speed=body.GetProperty("speed").GetDouble();
            if(speed is <0 or >32)return $"speed {speed} of {motion} body";
            bool visible=body.GetProperty("visible").GetBoolean(),windup=body.GetProperty("windup").GetBoolean(),
                staggered=body.GetProperty("staggered").GetBoolean();
            if(motion is not ("grounded" or "traversing" or "interrupted" or "airborne" or "hanging"))return "motion";
            if(windup&&(staggered||!visible)||staggered&&!visible||!visible&&speed!=0)return "body flags";
            if(entity==id)
            {
                found=true;
                foreach(var axis in new[]{"x","z","height"})
                    if(Math.Abs(body.GetProperty(axis).GetDouble()-self.GetProperty(axis).GetDouble())>.00001)return "own position mismatch";
                if(visible!=alive||staggered!=(stunned>0))return "own flags mismatch";
            }
        }
        if(!found)return "own body missing";
        if(Has("city"))
        {
            var city=root.GetProperty("city");
            if(city.EnumerateObject().Count()!=5||!VerticalCityProgram.Known(city.GetProperty("kind").GetString())||
               city.GetProperty("since").GetInt32() is var since&&(since<0||since>tick)||
               city.GetProperty("line").GetInt32() is var line&&(line<-1||line>=VerticalCityProgram.Spoken)||
               !(Math.Abs(city.GetProperty("x").GetSingle())<=80)||!(Math.Abs(city.GetProperty("z").GetSingle())<=64))return "city";
        }
        if(Has("openWindows"))
        {
            int previous=0;
            foreach(var window in root.GetProperty("openWindows").EnumerateArray())
            {
                if(window.GetInt32()<=previous||window.GetInt32()>256)return "open windows";
                previous=window.GetInt32();
            }
        }
        if(Has("moves"))
        {
            int previous=0;
            foreach(var move in root.GetProperty("moves").EnumerateArray())
            {
                if(move.EnumerateObject().Count()!=6)return "move fields";
                int mover=move.GetProperty("entityId").GetInt32(),done=move.GetProperty("tick").GetInt32(),
                    length=move.GetProperty("ticks").GetInt32();
                if(mover<=previous||!ids.Contains(mover)||length is <1 or >120||done<0||done>=length)return "move";
                previous=mover;
                if(move.GetProperty("kind").GetString() is not
                   ("reach" or "leap" or "shimmy" or "pull" or "lower" or "catch" or "return" or "out" or "in"))return "move kind";
                if(!InBounds(move.GetProperty("from"))||!InBounds(move.GetProperty("to")))return "move ends";
            }
        }
        if(Has("openDoors"))
        {
            int previous=0;
            foreach(var door in root.GetProperty("openDoors").EnumerateArray())
            {
                if(door.GetInt32()<=previous||door.GetInt32()>64)return "open doors";
                previous=door.GetInt32();
            }
        }
        if(Has("movables"))
        {
            var loose=root.GetProperty("movables").EnumerateArray().ToArray();
            if(loose.Length>64)return "movable count";
            var seen=new HashSet<int>();
            foreach(var item in loose)
            {
                if(item.EnumerateObject().Count()!=7||item.GetProperty("id").GetInt32() is <1 or >100000||
                   !seen.Add(item.GetProperty("id").GetInt32()))return "movable identity";
                if(item.GetProperty("kind").GetString() is not ("crate" or "barrel" or "jug" or "basket"))return "movable kind";
                var state=item.GetProperty("state").GetString();
                if(state is not ("resting" or "carried" or "flying" or "broken"))return "movable state";
                if(!InBounds(item))return $"position of {state} movable";
                int holder=item.GetProperty("holder").GetInt32();
                if(state=="carried"?!ids.Contains(holder):holder!=0)return "movable holder";
            }
        }
        if(Has("stairCues"))
        {
            var seen=new HashSet<string>();
            foreach(var cue in root.GetProperty("stairCues").EnumerateArray())
            {
                var kind=cue.GetProperty("kind").GetString();
                if(cue.EnumerateObject().Count()!=4||!ids.Contains(cue.GetProperty("entityId").GetInt32())||
                   kind is not ("request" or "brush" or "complaint" or "lean")||
                   cue.GetProperty("side").GetInt32() is not (-1 or 1))return $"stair cue {kind}";
                if(cue.GetProperty("until").GetInt32()-tick is <1 or >55)return $"stair cue duration of {kind}";
                if(!seen.Add(cue.GetProperty("entityId").GetInt32()+":"+kind))return "duplicate stair cue";
            }
        }
        var names=cast.ToString();
        if(roster.Length>0&&names!=roster)return "roster changed";
        roster=names;lastTick=tick;ownId=id;ack=sequence;
        return null;
    }
    // MaskyrSpatialBounds: the widest map's bounds.
    private static bool InBounds(JsonElement value)=>
        Math.Abs(value.GetProperty("x").GetDouble())<=80&&Math.Abs(value.GetProperty("z").GetDouble())<=64&&
        value.GetProperty("height").GetDouble() is >= -2 and <=22;
}
