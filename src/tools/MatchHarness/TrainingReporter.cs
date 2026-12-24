using System.Net.Http.Json;

namespace Game.Maskyr.MatchHarness;

// One finished match against the computer, for the account whose grant came with the session.
internal sealed record TrainingReport(string Grant,Guid MatchId,string Mode,string Difficulty,string Character,int Score,
    int Placement,string Outcome,int Targets,int Mistakes,int Falls);

internal sealed class TrainingReporter(HttpClient client,string? api,string? key,TimeSpan? pause=null,ILogger? logger=null)
{
    private const int Attempts=5;

    // Never holds the match loop: the client already has its scoreboard.
    internal void Submit(TrainingReport report)=>_=Task.Run(()=>SendAsync(report,CancellationToken.None));

    internal async Task<bool> SendAsync(TrainingReport report,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(api)||string.IsNullOrEmpty(key))return false;
        var wait=pause??TimeSpan.FromSeconds(1);
        for(int attempt=1;attempt<=Attempts;attempt++)
        {
            try
            {
                using var request=new HttpRequestMessage(HttpMethod.Post,new Uri(new Uri(api),"/internal/training/results"))
                {Content=JsonContent.Create(report)};
                request.Headers.Add("X-Maskyr-Server-Key",key);
                using var response=await client.SendAsync(request,ct);
                if(response.IsSuccessStatusCode)return true;
                // A refusal will not change by asking again.
                if((int)response.StatusCode<500)break;
            }
            catch(Exception e) when(e is HttpRequestException or TaskCanceledException&&!ct.IsCancellationRequested){}
            if(attempt<Attempts)await Task.Delay(wait*attempt,ct);
        }
        logger?.LogWarning("A finished training match could not be saved to the player statistics.");
        return false;
    }
}
