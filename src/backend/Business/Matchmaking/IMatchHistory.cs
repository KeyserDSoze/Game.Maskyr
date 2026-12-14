using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public interface IMatchHistory
{
    Task<PlayerStatistics> GetStatisticsAsync(Guid playerId,CancellationToken ct);
    Task<MatchHistoryPage> GetAsync(Guid playerId,int limit,CancellationToken ct);
}
