using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedAllocator
{
    Task<RankedAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct);
    Task<AdmissionTicket?> IssueTicketAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct);
    Task<RankedLoadout?> AdmitAsync(Guid matchId,string ticket,string runToken,CancellationToken ct);
}

// Ordered trusted candidate pool; selection and grant issuance are one transaction.
public interface IRankedCandidateAllocator
{
    Task<RankedAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct);
    Task<RankedAllocation?> AllocateQueuedAsync(CancellationToken ct);
}

// Read-only ownership preflight; the actual one-use admission remains worker-scoped.
public interface IRankedInvitationCheck
{
    Task<bool> CheckInvitationAsync(Guid matchId,Guid playerId,string ticket,CancellationToken ct);
}

// Readiness is worker-scoped; delivery is authenticated own-player only.
public interface IRankedTicketDelivery
{
    Task<bool> MarkReadyAsync(Guid matchId,string token,CancellationToken ct);
    Task<AdmissionTicket?> ClaimOwnTicketAsync(Guid playerId,CancellationToken ct);
}
