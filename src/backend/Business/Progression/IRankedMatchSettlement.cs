using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

/// <summary>Internal only. Requires independently authenticated authoritative server and validated completed match.
/// No HTTP endpoint or practice-harness caller is registered.</summary>
public interface IRankedMatchSettlement
{
    Task<IReadOnlyList<RankedAward>> SettleAsync(Guid matchId,IReadOnlyList<RankedScore> scores,CancellationToken ct);
}
