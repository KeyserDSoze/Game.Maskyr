using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedRatingReader
{
    Task<RankedRatingView> GetAsync(Guid playerId,CancellationToken ct);
    Task<RankedRatingChange?> GetChangeAsync(Guid playerId,Guid matchId,CancellationToken ct);
    Task<RankedRatingHistory> GetHistoryAsync(Guid playerId,int limit,long? beforePlayed,CancellationToken ct);
    Task<RankedRatingStanding> GetStandingAsync(Guid playerId,CancellationToken ct);
}
