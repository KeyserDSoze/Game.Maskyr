using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface ILoadoutStore
{
    Task<LoadoutSelection> GetAsync(Guid playerId,CancellationToken ct);
    Task<bool> SaveAsync(Guid playerId,LoadoutSelection selection,CancellationToken ct);
}
