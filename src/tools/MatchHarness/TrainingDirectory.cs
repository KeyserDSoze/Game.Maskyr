using System.Security.Cryptography;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record TrainingAllocation(Guid MatchId,string Ticket,string Mode,string Difficulty);
internal sealed class TrainingDirectory
{
    private readonly object gate=new();
    private readonly TimeProvider clock;
    private SoloTrainingSession? current,completed;
    private long allocatedAt,completedAt;
    private bool connected;
    private readonly Action<TrainingReport>? report;
    internal TrainingDirectory(TimeProvider? clock=null,Action<TrainingReport>? completed=null)
    {this.clock=clock??TimeProvider.System;report=completed;}
    private bool AllocationExpired=>clock.GetElapsedTime(allocatedAt)>=TimeSpan.FromSeconds(30);
    private void PruneCompleted()
    {
        if(completed!=null&&clock.GetElapsedTime(completedAt)>=TimeSpan.FromSeconds(60))completed=null;
    }
    internal static bool ValidGrant(string? value)=>value is null||value.Length==64&&value.All(char.IsAsciiHexDigitLower);
    internal TrainingAllocation? Create(string character,int palette,string? difficulty="standard",Guid? previous=null,string? previousTicket=null,
        string? mode=SoloTrainingSession.DefaultMode,string? profileGrant=null)
    {
        if(palette is not (4 or 6 or 8)||VerticalAvatarCatalog.Resolve(8,"social-v2",character,null)<0||
           !TrainingBotPolicy.TryParse(difficulty,out var level)||!SoloTrainingSession.Offers(mode)||
           !ValidGrant(profileGrant))return null;
        lock(gate)
        {
            PruneCompleted();
            // A retry can recover a lost leave response using the previous session's ticket.
            // A late socket release remains scoped to the old match ID.
            if(current is { } active&&previous==active.MatchId&&active.Cancel(previousTicket))
                Release(active.MatchId);
            // A finished match is only waiting for its socket to close: keep its receipt and free the slot.
            if(current is { } done&&done.Finished)Release(done.MatchId);
            if(current!=null&&(connected||!AllocationExpired))return null;
            var id=Guid.NewGuid();var key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            current=new SoloTrainingSession(id,key,character,RandomNumberGenerator.GetInt32(int.MaxValue),palette,level,mode!,profileGrant);
            connected=false;allocatedAt=clock.GetTimestamp();
            return new TrainingAllocation(id,key,current.Mode,TrainingBotPolicy.Id(level));
        }
    }
    internal bool TryClaim(Guid id,string? ticket,string? character,out SoloTrainingSession? session)
    {
        lock(gate)
        {
            session=null;
            if(current==null||connected||AllocationExpired||current.MatchId!=id||
               character!=current.Character||!current.TryClaim(id,ticket))return false;
            connected=true;session=current;return true;
        }
    }
    internal SoloResult? Result(Guid id,string? ticket)
    {
        lock(gate)
        {
            PruneCompleted();
            if(connected&&current is { } active&&active.MatchId==id)return active.Result(ticket);
            return completed is { } retained&&retained.MatchId==id?retained.Result(ticket):null;
        }
    }
    // A native client can leave before the socket close handshake completes.
    // The ticket cancels only its own session. A late release cannot affect a new one.
    internal bool Leave(Guid id,string? ticket)
    {
        lock(gate)
        {
            if(current is not { } active||active.MatchId!=id||!active.Cancel(ticket))return false;
            Release(id);return true;
        }
    }
    internal void Release(Guid id)
    {
        lock(gate)
        {
            PruneCompleted();
            if(current is not { } active||active.MatchId!=id)return;
            // Keep at most one terminal local receipt. An interrupted match never replaces it.
            if(connected&&active.Finished)
            {
                completed=active;completedAt=clock.GetTimestamp();
                if(active.Report() is { } finished)report?.Invoke(finished);
            }
            current=null;connected=false;
        }
    }
}
