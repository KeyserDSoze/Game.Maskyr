namespace Game.Maskyr.MatchHarness;

// Opt-in local dispatcher. Never runs inside the simulation tick loop.
internal sealed class RankedQueueDispatcher(RankedMatchDirectory rooms,ILogger<RankedQueueDispatcher> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(2));
        while(await timer.WaitForNextTickAsync(stoppingToken))
        {
            try{await rooms.AllocateQueuedAsync(stoppingToken);}
            catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception)
            {
                // Do not log request/response bodies, proof tokens or player identifiers.
                logger.LogWarning("Local ranked dispatch attempt failed; admission leases remain the recovery boundary.");
            }
        }
    }
}
