using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

/// <summary>
/// Legacy standalone persistence port. Not valid for managed match IDs, which
/// require the authoritative whole-roster lifecycle. Not exposed to HTTP clients.
/// </summary>
public interface IMatchXpSettlement
{
    Task<XpReceipt> SettleAsync(Guid matchId, Guid playerId, MatchOutcome outcome, CancellationToken cancellationToken);
}
