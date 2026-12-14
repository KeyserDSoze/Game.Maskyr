using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedAllocator
{
    Task<RankedAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct);
    Task<AdmissionTicket?> IssueTicketAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct);
    Task<RankedLoadout?> AdmitAsync(Guid matchId,string ticket,string runToken,CancellationToken ct);
}
