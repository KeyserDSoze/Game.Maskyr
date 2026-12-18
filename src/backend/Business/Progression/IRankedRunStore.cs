using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

// Trusted orchestration only. The token must never be delivered to a game client.
public interface IRankedRunStore
{
    Task<RankedRunGrant?> IssueAsync(Guid matchId,CancellationToken ct);
    Task<bool> StartAsync(Guid matchId,string token,CancellationToken ct);
    Task<bool> AbortAsync(Guid matchId,string token,CancellationToken ct);
    // Trusted bounded cleanup; no worker token required after the run becomes ineligible.
    Task<int> ReconcileExpiredAsync(int limit,CancellationToken ct);
}

public interface IRankedRunSettlement
{
    Task<IReadOnlyList<RankedAward>> SettleRunAsync(Guid matchId,string token,int terminalTick,IReadOnlyList<RankedScore> scores,CancellationToken ct);
}
