using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public interface IMatchHistory
{
    Task<MatchHistoryPage> GetAsync(Guid playerId,int limit,CancellationToken ct);
}
