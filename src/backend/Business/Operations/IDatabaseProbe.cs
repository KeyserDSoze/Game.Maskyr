namespace Game.Maskyr.Business.Operations;

public interface IDatabaseProbe
{
    Task CheckAsync(CancellationToken cancellationToken);
}
