using System.Buffers;
using System.Text.Json;

namespace Game.Maskyr.MatchHarness;

// One for each connection: turns a full frame into what changed since the frame sent before it.
// It works on frames as they leave, so one dropped on the way to a slow player never breaks the chain,
// and it treats every body alike: nothing in it tells players from townsfolk.
internal sealed class VerticalFrameDelta
{
    // A body that moved travels as these numbers and one of flags: visible, windup, staggered and motion.
    private static readonly string[] Numbers=["x","z","height","facingX","facingZ","speed"];
    private static readonly string[] Motions=["grounded","traversing","interrupted","airborne","hanging"];
    private readonly Dictionary<int,(int Appearance,string Text)> bodies=new();
    private readonly Dictionary<int,string> things=new();

    internal byte[] Next(byte[] frame)
    {
        using var doc=JsonDocument.Parse(frame);
        var root=doc.RootElement;
        bool running=root.GetProperty("state").GetString()=="running";
        var entities=root.GetProperty("entities");
        // Only the same bodies as before can be told by what changed.
        bool follows=running&&bodies.Count==entities.GetArrayLength();
        var moved=new List<(int Id,JsonElement Body)>();
        foreach(var body in entities.EnumerateArray())
        {
            int id=body.GetProperty("entityId").GetInt32(),appearance=body.GetProperty("appearance").GetInt32();
            var text=body.GetRawText();
            if(!bodies.TryGetValue(id,out var before)||before.Appearance!=appearance)follows=false;
            else if(before.Text!=text)moved.Add((id,body));
            bodies[id]=(appearance,text);
        }
        var changed=new List<JsonElement>();
        int loose=0;
        if(root.TryGetProperty("movables",out var list))foreach(var thing in list.EnumerateArray())
        {
            int id=thing.GetProperty("id").GetInt32();
            var text=thing.GetRawText();
            if(!things.TryGetValue(id,out var before))follows=false;
            else if(before!=text)changed.Add(thing);
            things[id]=text;loose++;
        }
        // What is left unsaid stays as it was, so whatever disappears takes a whole frame.
        if(!running||bodies.Count!=entities.GetArrayLength()||things.Count!=loose){bodies.Clear();things.Clear();follows=false;}
        if(!follows)return frame;

        var buffer=new ArrayBufferWriter<byte>(4096);
        using(var writer=new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach(var property in root.EnumerateObject())
            {
                if(property.NameEquals("movables"))
                {
                    if(changed.Count==0)continue;
                    writer.WriteStartArray("movables");
                    foreach(var thing in changed)thing.WriteTo(writer);
                    writer.WriteEndArray();
                    continue;
                }
                if(!property.NameEquals("entities")){property.WriteTo(writer);continue;}
                writer.WriteStartArray("moved");
                foreach(var (id,body) in moved)
                {
                    writer.WriteStartArray();
                    writer.WriteNumberValue(id);
                    foreach(var number in Numbers)body.GetProperty(number).WriteTo(writer);
                    writer.WriteNumberValue((body.GetProperty("visible").GetBoolean()?1:0)|(body.GetProperty("windup").GetBoolean()?2:0)|
                        (body.GetProperty("staggered").GetBoolean()?4:0)|Array.IndexOf(Motions,body.GetProperty("motion").GetString())<<3);
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }
}
