using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public interface IPracticeLobbyStore
{
    Task<LobbyView?> GetAsync(Guid playerId,CancellationToken ct);
    Task<CreatedLobby?> CreateAsync(Guid playerId,string mode,CancellationToken ct);
    Task<LobbyView?> JoinAsync(Guid playerId,string inviteCode,CancellationToken ct);
    Task<bool> LeaveAsync(Guid playerId,CancellationToken ct);
    Task<QueueView?> StartAsync(Guid playerId,CancellationToken ct);
}
