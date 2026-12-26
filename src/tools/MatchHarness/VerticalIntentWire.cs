using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Strict v2 intent contract; used only by the explicit vertical study socket route.
internal static class VerticalIntentWire
{
    internal static bool TryDecode(string json,out VerticalIntent intent)
    {
        intent=default;
        if(json.Length>2048)return false;
        try
        {
            using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=2});
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return false;
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var property in root.EnumerateObject())
                if(!names.Add(property.Name)||property.Name is not ("version" or "sequence" or "x" or "z" or "run" or "action" or "target" or "link"))return false;
            if(names.Count!=8||!root.GetProperty("version").TryGetInt32(out int version)||version!=2||
               !root.GetProperty("sequence").TryGetInt32(out int seq)||
               !root.GetProperty("x").TryGetSingle(out float x)||!root.GetProperty("z").TryGetSingle(out float z)||
               !root.GetProperty("target").TryGetInt32(out int target)||!root.GetProperty("link").TryGetInt32(out int link))return false;
            var run=root.GetProperty("run");if(run.ValueKind is not (JsonValueKind.True or JsonValueKind.False))return false;
            var action=root.GetProperty("action").GetString() switch
            {"none"=>VerticalAction.None,"jump"=>VerticalAction.Jump,"traverse"=>VerticalAction.Traverse,
             "strike"=>VerticalAction.Strike,"parry"=>VerticalAction.Parry,"social"=>VerticalAction.Social,"interact"=>VerticalAction.Interact,"yield"=>VerticalAction.Yield,"release"=>VerticalAction.Release,"pass"=>VerticalAction.Pass,"use"=>VerticalAction.Use,_=>(VerticalAction)(-1)};
            var result=new VerticalIntent(seq,x,z,run.GetBoolean(),action,target,link);
            if(!result.Valid)return false;
            intent=result;return true;
        }
        catch(JsonException){return false;}
        catch(InvalidOperationException){return false;}
        catch(FormatException){return false;}
    }
}
