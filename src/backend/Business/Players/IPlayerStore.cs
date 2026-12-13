using Game.Maskyr.Domains.Players;

namespace Game.Maskyr.Business.Players;

public interface IPlayerStore
{
    Task<PlayerProfile> FindOrCreateAsync(ExternalIdentity identity, CancellationToken cancellationToken);
}
