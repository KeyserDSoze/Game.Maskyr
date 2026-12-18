using System.Net.Http.Json;

namespace Game.Maskyr.MatchHarness;

public sealed record HarnessAdmission(Guid MatchId,Guid PlayerId,int Slot,int Population,string Mode,
    string PolicyVersion,DateTimeOffset MatchExpiresAt,string Kind="practice",bool Resumed=false,string? CharacterId=null);

public sealed record HarnessScore(int Slot,int Score);

public interface IMatchAdmissionClient
{
    Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<HarnessScore>? scores=null);
    Task<HarnessAdmission?> AdmitAsync(Guid matchId,string ticket,CancellationToken ct);
    Task<HarnessAdmission?> AdmitVerticalAsync(Guid matchId,string ticket,CancellationToken ct)=>AdmitAsync(matchId,ticket,ct);
}

internal sealed class LocalAdmissionClient : IMatchAdmissionClient,IDisposable
{
    private readonly HttpClient http;
    private readonly string key;

    public LocalAdmissionClient(IConfiguration configuration)
    {
        key=configuration["MatchServer:Key"]??"";
        if(key.Length!=64||!key.All(Uri.IsHexDigit))
            throw new InvalidOperationException("Configure the local server-only 64-hex key.");
        var address=configuration["Harness:Api"]??"http://127.0.0.1:8080";
        if(!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Host!="127.0.0.1"||
            (uri.Scheme!="http"&&uri.Scheme!="https")||uri.AbsolutePath!="/"||
            uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0)
            throw new InvalidOperationException("Harness API must be a loopback origin.");
        http=new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false,UseProxy=false})
        {BaseAddress=uri,Timeout=TimeSpan.FromSeconds(5)};
    }
    public Task<HarnessAdmission?> AdmitAsync(Guid matchId,string ticket,CancellationToken ct)=>AdmitCoreAsync(matchId,ticket,false,ct);
    public Task<HarnessAdmission?> AdmitVerticalAsync(Guid matchId,string ticket,CancellationToken ct)=>AdmitCoreAsync(matchId,ticket,true,ct);
    private async Task<HarnessAdmission?> AdmitCoreAsync(Guid matchId,string ticket,bool vertical,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,"/internal/matches/admit");
        request.Headers.Add("X-Maskyr-Server-Key",key);
        if(vertical)request.Headers.Add("X-Maskyr-Vertical","1");
        request.Content=JsonContent.Create(new{matchId,ticket});
        using var response=await http.SendAsync(request,ct);
        if(!response.IsSuccessStatusCode)return null;
        return await response.Content.ReadFromJsonAsync<HarnessAdmission>(cancellationToken:ct);
    }
    public async Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<HarnessScore>? scores=null)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,"/internal/matches/practice-close");
        request.Headers.Add("X-Maskyr-Server-Key",key);
        request.Content=JsonContent.Create(new{matchId,state,scores});
        using var response=await http.SendAsync(request,ct);
        return response.IsSuccessStatusCode;
    }
    public void Dispose()=>http.Dispose();
}
