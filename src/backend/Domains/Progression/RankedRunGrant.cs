namespace Game.Maskyr.Domains.Progression;

public sealed record RankedRunGrant(Guid MatchId,string Token,DateTimeOffset ExpiresAt);
public static class RankedRunRules
{
    public const int DurationSeconds=480,TickRate=30,TerminalTick=DurationSeconds*TickRate;
    public const int ReconciliationLimit=100;
    public const int ResumeGraceSeconds=15,ResumeTicketSeconds=10;
}
