using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public interface IMatchHistory
{
    Task<PlayerStatistics> GetStatisticsAsync(Guid playerId,CancellationToken ct);
    Task<MatchHistoryPage> GetAsync(Guid playerId,int limit,CancellationToken ct);
}

// Exact own closed result, independent of bounded recent history.
public interface IMatchReceiptReader
{
    Task<MatchHistoryEntry?> GetMatchAsync(Guid playerId,Guid matchId,CancellationToken ct);
}
