using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedIntentQueue
{
    Task<RankedQueueStatus> GetAsync(Guid playerId,CancellationToken ct);
    Task<RankedQueueStatus> JoinAsync(Guid playerId,CancellationToken ct);
    Task LeaveAsync(Guid playerId,CancellationToken ct);
}
