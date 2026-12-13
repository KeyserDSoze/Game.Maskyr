using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

/// <summary>
/// Internal persistence port. Call only after a trusted match result has been validated.
/// This contract is deliberately not exposed to HTTP clients.
/// </summary>
public interface IMatchXpSettlement
{
    Task<XpReceipt> SettleAsync(Guid matchId, Guid playerId, MatchOutcome outcome, CancellationToken cancellationToken);
}
