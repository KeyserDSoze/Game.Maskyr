using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Business.Progression;

public interface IProgressionReader
{
    Task<ProgressionSnapshot?> GetAsync(ExternalIdentity identity, CancellationToken cancellationToken);
}
