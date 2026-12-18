using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IRankedSeasonStore
{
    // Trusted scheduling only. No public/admin HTTP creation route.
    Task<bool> CreateAsync(string key,DateTimeOffset startsAt,DateTimeOffset endsAt,CancellationToken ct);
    Task<RankedSeasonView> GetAsync(Guid playerId,string? seasonKey,CancellationToken ct);
    Task<RankedSeasonHistory> GetHistoryAsync(Guid playerId,int limit,CancellationToken ct);
}
