using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedResumeStore
{
    Task<bool> OpenAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct);
    Task<AdmissionTicket?> ClaimAsync(Guid playerId,Guid matchId,CancellationToken ct);
    Task<RankedLoadout?> ConsumeAsync(Guid matchId,string ticket,string runToken,CancellationToken ct);
}
