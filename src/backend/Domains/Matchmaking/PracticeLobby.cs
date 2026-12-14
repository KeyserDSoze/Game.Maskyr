namespace Game.Maskyr.Domains.Matchmaking;

public sealed record LobbyView(Guid LobbyId,string Mode,int MemberCount,bool IsOwner,DateTimeOffset ExpiresAt);
public sealed record CreatedLobby(LobbyView Lobby,string InviteCode);
