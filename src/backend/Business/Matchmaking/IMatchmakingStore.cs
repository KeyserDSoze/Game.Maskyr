using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public interface IMatchmakingStore
{
    Task<QueueView> JoinAsync(Guid playerId,CancellationToken ct,string mode=PracticeModes.Default);
    Task<QueueView> GetAsync(Guid playerId,CancellationToken ct);
    Task<bool> LeaveAsync(Guid playerId,CancellationToken ct);
    Task<AdmissionTicket?> IssueResumeAsync(Guid playerId,Guid matchId,CancellationToken ct);
    Task<AdmissionTicket?> IssueAsync(Guid playerId,CancellationToken ct);
    Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<PracticeScore>? scores=null);
    Task<MatchAdmission?> ConsumeAsync(Guid matchId,string token,CancellationToken ct);
}
