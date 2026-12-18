namespace Game.Maskyr.Domains.Matchmaking;

public sealed record QueueView(string State, Guid? MatchId = null, int? Slot = null,
    DateTimeOffset? ExpiresAt = null, string? Mode = null,bool Admitted=false);
public sealed record AdmissionTicket(Guid MatchId, string Token, DateTimeOffset ExpiresAt);
public sealed record MatchAdmission(Guid MatchId, Guid PlayerId, int Slot, int Population,
    string Mode, string PolicyVersion, DateTimeOffset MatchExpiresAt,string Kind="practice",bool Resumed=false);
