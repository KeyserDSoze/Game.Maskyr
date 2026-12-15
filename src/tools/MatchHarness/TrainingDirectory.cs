using System.Security.Cryptography;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record TrainingAllocation(Guid MatchId,string Ticket,string Mode);
internal sealed class TrainingDirectory
{
    private readonly object gate=new();
    private SoloTrainingSession? current;
    private DateTimeOffset expires;
    private bool connected;
    internal TrainingAllocation? Create(string character,int palette)
    {
        if(palette is not (4 or 6 or 8)||VerticalAvatarCatalog.Resolve(8,"social-v2",character,null)<0)return null;
        lock(gate)
        {
            if(current!=null&&(connected||DateTimeOffset.UtcNow<expires))return null;
            var id=Guid.NewGuid();var key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            current=new SoloTrainingSession(id,key,character,RandomNumberGenerator.GetInt32(int.MaxValue),palette);
            connected=false;expires=DateTimeOffset.UtcNow.AddSeconds(30);
            return new TrainingAllocation(id,key,SoloTrainingSession.Mode);
        }
    }
    internal bool TryClaim(Guid id,string? ticket,string? character,out SoloTrainingSession? session)
    {
        lock(gate)
        {
            session=null;
            if(current==null||connected||DateTimeOffset.UtcNow>=expires||current.MatchId!=id||
               character!=current.Character||!current.TryClaim(id,ticket))return false;
            connected=true;session=current;return true;
        }
    }
    internal void Release(Guid id)
    {lock(gate){if(current?.MatchId==id){current=null;connected=false;}}}
}
