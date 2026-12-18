using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

/// <summary>Internal preparation for a trusted ranked allocation; no public endpoint or practice caller.</summary>
public interface IRankedLoadoutPinning
{
    Task<IReadOnlyList<RankedLoadout>> PinAsync(Guid matchId,CancellationToken ct);
}
