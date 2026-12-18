using System.Threading.Channels;

namespace Game.Maskyr.MatchHarness;

internal sealed record PracticeClosure(Guid MatchId,string State,HarnessScore[]? Scores=null);
internal sealed class PracticeClosureQueue
{
    // At most 32 rooms, each emits one terminal event. No network work in simulation ticks.
    public Channel<PracticeClosure> Items{get;}=Channel.CreateBounded<PracticeClosure>(
        new BoundedChannelOptions(64){FullMode=BoundedChannelFullMode.Wait,SingleReader=true,SingleWriter=false});
}
internal sealed class PracticeClosureWorker(PracticeClosureQueue queue,IMatchAdmissionClient client,
    ILogger<PracticeClosureWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach(var item in queue.Items.Reader.ReadAllAsync(stoppingToken))
        {
            bool reported=false;
            for(int attempt=0;attempt<3&&!reported;attempt++)
            {
                try{reported=await client.ClosePracticeAsync(item.MatchId,item.State,stoppingToken,item.Scores);}
                catch(Exception error) when(error is HttpRequestException or TaskCanceledException)
                {
                    if(stoppingToken.IsCancellationRequested)return;
                }
                if(!reported&&attempt<2)await Task.Delay(500*(attempt+1),stoppingToken);
            }
            if(!reported)logger.LogWarning("Practice closure not acknowledged; lease expiration remains the fallback.");
        }
    }
}
