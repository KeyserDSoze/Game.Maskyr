using System.Net;
using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class TrainingReportTests
{
    private static readonly string Grant=new('a',64);

    [Fact]
    public void AFinishedMatchIsReportedOnceForTheSignedInPlayer()
    {
        var reports=new List<TrainingReport>();
        var directory=new TrainingDirectory(completed:reports.Add);
        var allocation=directory.Create("scholar",8,"expert",mode:"contract",profileGrant:Grant)!;
        Assert.True(directory.TryClaim(allocation.MatchId,allocation.Ticket,"scholar",out var session));
        while(!session!.Finished)session.Advance();
        directory.Release(allocation.MatchId);
        directory.Release(allocation.MatchId);

        var report=Assert.Single(reports);
        Assert.Equal((Grant,allocation.MatchId,"contract","expert","scholar"),
            (report.Grant,report.MatchId,report.Mode,report.Difficulty,report.Character));
        var scores=session.Result(allocation.Ticket)!.Scores.Select(s=>s.Score).ToArray();
        Assert.Equal(scores[0],report.Score);
        Assert.Equal(1+scores.Count(s=>s>scores[0]),report.Placement);
        Assert.Equal(report.Placement>1?"Defeat":scores.Count(s=>s==scores[0])>1?"Draw":"Victory",report.Outcome);
        Assert.True(report.Targets>=0&&report.Mistakes>=0&&report.Falls>=0);
    }

    [Fact]
    public void NothingIsReportedWithoutAnAccountOrForAnAbandonedMatch()
    {
        var reports=new List<TrainingReport>();
        var directory=new TrainingDirectory(completed:reports.Add);
        var anonymous=directory.Create("merchant",8)!;
        Assert.True(directory.TryClaim(anonymous.MatchId,anonymous.Ticket,"merchant",out var first));
        while(!first!.Finished)first.Advance();
        directory.Release(anonymous.MatchId);

        var abandoned=directory.Create("merchant",8,profileGrant:Grant)!;
        Assert.True(directory.TryClaim(abandoned.MatchId,abandoned.Ticket,"merchant",out var second));
        second!.Advance();
        Assert.True(directory.Leave(abandoned.MatchId,abandoned.Ticket));
        Assert.Empty(reports);
        Assert.Null(directory.Create("merchant",8,profileGrant:"not-a-grant"));
    }

    private sealed class Api(params HttpStatusCode[] answers):HttpMessageHandler
    {
        public readonly List<(string Url,string Key,string Body)> Calls=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            Calls.Add((request.RequestUri!.ToString(),request.Headers.GetValues("X-Maskyr-Server-Key").Single(),
                await request.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(answers[Math.Min(Calls.Count,answers.Length)-1]);
        }
    }

    private static TrainingReport Report()=>new(Grant,Guid.NewGuid(),"deathmatch","standard","noble",100,2,"Defeat",1,0,1);

    [Fact]
    public async Task ReportsCarryTheMachineKeyAndRetryOnlyWhileTheApiIsUnavailable()
    {
        var api=new Api(HttpStatusCode.ServiceUnavailable,HttpStatusCode.NoContent);
        var reporter=new TrainingReporter(new HttpClient(api),"http://api:8080",new string('b',64),TimeSpan.FromMilliseconds(1));
        var report=Report();
        Assert.True(await reporter.SendAsync(report,CancellationToken.None));
        Assert.Equal(2,api.Calls.Count);
        Assert.All(api.Calls,c=>Assert.Equal(("http://api:8080/internal/training/results",new string('b',64)),(c.Url,c.Key)));
        using var body=JsonDocument.Parse(api.Calls[0].Body);
        Assert.Equal(report.MatchId,body.RootElement.GetProperty("matchId").GetGuid());
        Assert.Equal(2,body.RootElement.GetProperty("placement").GetInt32());
        Assert.Equal(11,body.RootElement.EnumerateObject().Count());

        var refused=new Api(HttpStatusCode.NotFound);
        Assert.False(await new TrainingReporter(new HttpClient(refused),"http://api:8080",new string('b',64),TimeSpan.FromMilliseconds(1))
            .SendAsync(report,CancellationToken.None));
        Assert.Single(refused.Calls);

        var off=new Api(HttpStatusCode.NoContent);
        Assert.False(await new TrainingReporter(new HttpClient(off),null,null,TimeSpan.FromMilliseconds(1)).SendAsync(report,CancellationToken.None));
        Assert.Empty(off.Calls);
    }
}
