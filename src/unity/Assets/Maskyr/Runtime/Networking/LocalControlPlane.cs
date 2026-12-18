using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Maskyr.Networking
{
    // Desktop-only local OIDC exercise. No machine secret, token persistence or arbitrary URL input.
    public sealed class LocalControlPlane : IDisposable
    {
        private const string ClientId="maskyr-local-client";
        private const string Callback="http://127.0.0.1:8765/callback";
        private readonly string api,issuer;
        private readonly HttpClient http=new HttpClient(new HttpClientHandler
            {AllowAutoRedirect=false,UseProxy=false}) {Timeout=TimeSpan.FromSeconds(15)};
        [Serializable] private sealed class TokenReply {public string access_token,refresh_token;public int expires_in;}
        private string accessToken,refreshToken;
        private DateTimeOffset accessUntil;

        public LocalControlPlane(int apiPort,int identityPort)
        {
            if(apiPort<1||apiPort>65535||identityPort<1||identityPort>65535)
                throw new ArgumentOutOfRangeException(nameof(apiPort));
            api="http://127.0.0.1:"+apiPort;
            issuer="http://127.0.0.1:"+identityPort+"/realms/maskyr";
        }

        public async Task<string> SignInAsync(Action<string> openBrowser,CancellationToken ct)
        {
            var state=RandomUrlToken();
            var verifier=RandomUrlToken();
            string challenge;
            using(var sha=SHA256.Create()) challenge=UrlToken(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            var parameters=new Dictionary<string,string>
            {
                ["client_id"]=ClientId,["redirect_uri"]=Callback,["response_type"]="code",
                ["scope"]="openid",["state"]=state,["code_challenge"]=challenge,
                ["code_challenge_method"]="S256",["prompt"]="login"
            };
            string authorization;
            using(var query=new FormUrlEncodedContent(parameters))
                authorization=issuer+"/protocol/openid-connect/auth?"+await query.ReadAsStringAsync();
            string code=null;
            using(var listener=new HttpListener())
            using(var login=CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                login.CancelAfter(TimeSpan.FromMinutes(3));
                listener.Prefixes.Add("http://127.0.0.1:8765/");
                listener.Start();
                using(var registration=login.Token.Register(()=>listener.Close()))
                {
                    openBrowser(authorization);
                    while(code==null)
                    {
                        login.Token.ThrowIfCancellationRequested();
                        HttpListenerContext context;
                        try {context=await listener.GetContextAsync();}
                        catch(HttpListenerException) when(login.IsCancellationRequested)
                        {throw new OperationCanceledException(login.Token);}
                        catch(ObjectDisposedException) when(login.IsCancellationRequested)
                        {throw new OperationCanceledException(login.Token);}
                        var request=context.Request;
                        var states=request.QueryString.GetValues("state");
                        var codes=request.QueryString.GetValues("code");
                        var issuers=request.QueryString.GetValues("iss");
                        bool valid=request.HttpMethod=="GET"&&request.Url.AbsolutePath=="/callback"&&
                            states!=null&&states.Length==1&&string.Equals(states[0],state,StringComparison.Ordinal)&&
                            (issuers==null||(issuers.Length==1&&issuers[0]==issuer));
                        bool success=valid&&request.QueryString["error"]==null&&codes!=null&&codes.Length==1&&
                            !string.IsNullOrEmpty(codes[0]);
                        var text=success?"Maskyr: return to the game. / Torna al gioco.":
                            "Maskyr: invalid or cancelled login. / Accesso non valido o annullato.";
                        var bytes=Encoding.UTF8.GetBytes(text);
                        context.Response.StatusCode=success?200:400;
                        context.Response.ContentType="text/plain; charset=utf-8";
                        context.Response.ContentLength64=bytes.Length;
                        context.Response.Headers["Cache-Control"]="no-store";
                        try {await context.Response.OutputStream.WriteAsync(bytes,0,bytes.Length,login.Token);}
                        finally {context.Response.Close();}
                        if(success)code=codes[0];
                        else if(valid)throw new InvalidOperationException("Login cancelled.");
                    }
                }
            }

            using(var form=new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["grant_type"]="authorization_code",["client_id"]=ClientId,["redirect_uri"]=Callback,
                ["code"]=code,["code_verifier"]=verifier
            }))
            using(var response=await http.PostAsync(issuer+"/protocol/openid-connect/token",form,ct))
            {
                response.EnsureSuccessStatusCode();
                var result=JsonUtility.FromJson<TokenReply>(await response.Content.ReadAsStringAsync());
                if(result==null||string.IsNullOrEmpty(result.access_token))throw new InvalidOperationException("No access token.");
                AcceptToken(result);
                return accessToken;
            }
        }

        private void AcceptToken(TokenReply result)
        {
            if(result==null||string.IsNullOrEmpty(result.access_token))throw new InvalidOperationException("No access token.");
            accessToken=result.access_token;
            if(!string.IsNullOrEmpty(result.refresh_token))refreshToken=result.refresh_token;
            accessUntil=DateTimeOffset.UtcNow.AddSeconds(Math.Max(0,Math.Min(3600,result.expires_in)));
        }

        // All control-plane calls are sequential within one game session. No tokens on disk or in logs.
        private async Task<string> FreshToken(string initial,CancellationToken ct)
        {
            if(string.IsNullOrEmpty(accessToken))return initial;
            if(DateTimeOffset.UtcNow.AddSeconds(30)<accessUntil||string.IsNullOrEmpty(refreshToken))return accessToken;
            using(var form=new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["grant_type"]="refresh_token",["client_id"]=ClientId,["refresh_token"]=refreshToken
            }))
            using(var response=await http.PostAsync(issuer+"/protocol/openid-connect/token",form,ct))
            {
                response.EnsureSuccessStatusCode();
                AcceptToken(JsonUtility.FromJson<TokenReply>(await response.Content.ReadAsStringAsync()));
                return accessToken;
            }
        }

        private static string RandomUrlToken()
        {
            var data=new byte[32];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(data);
            return UrlToken(data);
        }
        private static string UrlToken(byte[] bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');

        public async Task<string> PlayerIdAsync(string token,CancellationToken ct)
        {
            var player=await Request<PlayerProfileMessage>(HttpMethod.Post,"/api/players/me",token,ct);
            if(!Guid.TryParse(player.id,out var id)||id==Guid.Empty)throw new InvalidOperationException("Invalid player identity.");
            return id.ToString("D");
        }

        public async Task<TicketMessage> ClaimRankedTicketAsync(string token,CancellationToken ct)
        {
            var ticket=await Request<TicketMessage>(HttpMethod.Post,"/api/players/me/ranked-ticket",token,ct,null,true,true);
            if(ticket!=null)SnapshotValidation.ValidateRankedTicket(ticket,DateTimeOffset.UtcNow);
            return ticket;
        }

        public async Task<TicketMessage> ClaimRankedResumeAsync(string token,Guid match,CancellationToken ct)
        {
            var ticket=await Request<TicketMessage>(HttpMethod.Post,"/api/players/me/ranked-resume",token,ct,
                new ResumeRequest{matchId=match.ToString("D")},true);
            if(ticket!=null)SnapshotValidation.ValidateRankedResumeTicket(ticket,match,DateTimeOffset.UtcNow);
            return ticket;
        }

        public async Task<RankedQueueMessage> RankedQueueAsync(string token,bool join,CancellationToken ct)
        {
            var status=await Request<RankedQueueMessage>(join?HttpMethod.Post:HttpMethod.Get,
                "/api/players/me/ranked-queue",token,ct);
            SnapshotValidation.ValidateRankedQueue(status);
            return status;
        }

        public async Task LeaveRankedQueueAsync(string token,CancellationToken ct)
        {
            using(var request=ApiRequest(HttpMethod.Delete,"/api/players/me/ranked-queue",await FreshToken(token,ct)))
            using(var response=await http.SendAsync(request,ct))response.EnsureSuccessStatusCode();
        }

        public async Task<bool> CheckRankedInvitationAsync(string token,Guid match,string ticket,CancellationToken ct)
        {
            if(!SnapshotValidation.ValidRankedInvitation(match.ToString("D"),ticket))return false;
            using(var request=ApiRequest(HttpMethod.Post,"/api/players/me/ranked-invitation",await FreshToken(token,ct)))
            {
                request.Content=new StringContent(JsonUtility.ToJson(new RankedInvitationRequest{matchId=match.ToString("D"),ticket=ticket}),
                    Encoding.UTF8,"application/json");
                using(var response=await http.SendAsync(request,ct))
                {
                    if(response.StatusCode==HttpStatusCode.Conflict||response.StatusCode==HttpStatusCode.NotFound)return false;
                    response.EnsureSuccessStatusCode();
                    return response.StatusCode==HttpStatusCode.NoContent;
                }
            }
        }

        public async Task<MatchHistoryItem> RankedReceiptAsync(string token,Guid match,CancellationToken ct)
        {
            var receipt=await Request<MatchHistoryItem>(HttpMethod.Get,"/api/players/me/matches/"+match.ToString("D"),
                token,ct,null,false,true);
            if(receipt!=null)SnapshotValidation.ValidateRankedReceipt(receipt,match);
            return receipt;
        }

        public Task<ProgressionMessage> ProgressionAsync(string token,CancellationToken ct)=>
            Request<ProgressionMessage>(HttpMethod.Get,"/api/players/me/progression",token,ct);
        public async Task<RankedRatingMessage> RatingAsync(string token,CancellationToken ct)
        {
            var rating=await Request<RankedRatingMessage>(HttpMethod.Get,"/api/players/me/rating",token,ct,null,false,true);
            if(rating!=null)SnapshotValidation.ValidateRating(rating);
            return rating;
        }
        public async Task<RankedRatingStandingMessage> RatingStandingAsync(string token,CancellationToken ct)
        {
            var standing=await Request<RankedRatingStandingMessage>(HttpMethod.Get,"/api/players/me/rating/standing",token,ct,null,false,true);
            if(standing!=null)SnapshotValidation.ValidateRatingStanding(standing);
            return standing;
        }

        public async Task<RankedRatingHistoryMessage> RatingHistoryAsync(string token,int limit,long? beforePlayed,CancellationToken ct)
        {
            if(limit<1||limit>50||(beforePlayed.HasValue&&beforePlayed.Value<1))throw new ArgumentOutOfRangeException(nameof(limit));
            var path="/api/players/me/rating/history?limit="+limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(beforePlayed.HasValue)path+="&beforePlayed="+beforePlayed.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var history=await Request<RankedRatingHistoryMessage>(HttpMethod.Get,path,token,ct,null,false,true);
            if(history!=null)SnapshotValidation.ValidateRatingHistory(history,limit,beforePlayed);
            return history;
        }

        public async Task<RankedRatingChangeMessage> RatingChangeAsync(string token,Guid match,CancellationToken ct)
        {
            var change=await Request<RankedRatingChangeMessage>(HttpMethod.Get,
                "/api/players/me/matches/"+match.ToString("D")+"/rating",token,ct,null,false,true);
            if(change!=null)SnapshotValidation.ValidateRatingChange(change,match);
            return change;
        }
        public async Task<RankedSeasonMessage> SeasonAsync(string token,CancellationToken ct)
        {
            var season=await Request<RankedSeasonMessage>(HttpMethod.Get,"/api/players/me/season",token,ct);
            SnapshotValidation.ValidateSeason(season);
            return season;
        }
        public async Task<RankedSeasonHistoryMessage> SeasonHistoryAsync(string token,CancellationToken ct)
        {
            var history=await Request<RankedSeasonHistoryMessage>(HttpMethod.Get,"/api/players/me/seasons?limit=12",token,ct);
            SnapshotValidation.ValidateSeasonHistory(history);
            return history;
        }
        public Task<PlayerStatisticsMessage> StatisticsAsync(string token,CancellationToken ct)=>
            Request<PlayerStatisticsMessage>(HttpMethod.Get,"/api/players/me/statistics",token,ct);
        public Task<MatchHistoryMessage> HistoryAsync(string token,CancellationToken ct)=>
            Request<MatchHistoryMessage>(HttpMethod.Get,"/api/players/me/matches?limit=20",token,ct);
        public Task<LoadoutMessage> LoadoutAsync(string token,CancellationToken ct)=>
            Request<LoadoutMessage>(HttpMethod.Get,"/api/players/me/loadout",token,ct);
        public Task<LoadoutMessage> SaveLoadoutAsync(string token,LoadoutMessage selection,CancellationToken ct)=>
            Request<LoadoutMessage>(HttpMethod.Put,"/api/players/me/loadout",token,ct,selection);
        public Task<LobbyStatusMessage> LobbyAsync(string token,CancellationToken ct)=>
            Request<LobbyStatusMessage>(HttpMethod.Get,"/api/lobbies/me",token,ct);
        public Task<CreatedLobbyMessage> CreateLobbyAsync(string token,string mode,CancellationToken ct)=>
            Request<CreatedLobbyMessage>(HttpMethod.Post,"/api/lobbies",token,ct,new CreateLobbyRequest{mode=mode},true);
        public Task<LobbyMessage> JoinLobbyAsync(string token,string invite,CancellationToken ct)=>
            Request<LobbyMessage>(HttpMethod.Post,"/api/lobbies/join",token,ct,new JoinLobbyRequest{inviteCode=invite},true);
        public Task<QueueMessage> StartLobbyAsync(string token,CancellationToken ct)=>
            Request<QueueMessage>(HttpMethod.Post,"/api/lobbies/start",token,ct,null,true);
        public async Task LeaveLobbyAsync(string token,CancellationToken ct)
        {
            using(var request=ApiRequest(HttpMethod.Delete,"/api/lobbies/me",await FreshToken(token,ct)))
            using(var response=await http.SendAsync(request,ct))response.EnsureSuccessStatusCode();
        }
        public Task<QueueMessage> JoinAsync(string token,CancellationToken ct,string mode=Maskyr.Rules.PracticeModeCatalog.Deathmatch)=>
            Request<QueueMessage>(HttpMethod.Post,"/api/matchmaking/join?mode="+Uri.EscapeDataString(mode),token,ct);
        public Task<QueueMessage> ViewAsync(string token,CancellationToken ct)=>
            Request<QueueMessage>(HttpMethod.Get,"/api/matchmaking/me",token,ct);
        public Task<TicketMessage> ResumeAsync(string token,string matchId,CancellationToken ct)=>
            Request<TicketMessage>(HttpMethod.Post,"/api/matchmaking/resume",token,ct,new ResumeRequest{matchId=matchId},true,true);
        public Task<TicketMessage> TicketAsync(string token,CancellationToken ct)=>
            Request<TicketMessage>(HttpMethod.Post,"/api/matchmaking/ticket",token,ct);

        public async Task CancelQueueAsync(string token,CancellationToken ct)
        {
            using(var request=ApiRequest(HttpMethod.Delete,"/api/matchmaking/me",await FreshToken(token,ct)))
            using(var response=await http.SendAsync(request,ct)) { }
        }
        private HttpRequestMessage ApiRequest(HttpMethod method,string path,string token)
        {
            var request=new HttpRequestMessage(method,api+path);
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            return request;
        }
        private async Task<T> Request<T>(HttpMethod method,string path,string token,CancellationToken ct,object body=null,bool allowConflict=false,bool allowMissing=false) where T:class
        {
            using(var request=ApiRequest(method,path,await FreshToken(token,ct)))
            {
                if(body!=null)request.Content=new StringContent(JsonUtility.ToJson(body),Encoding.UTF8,"application/json");
                using(var response=await http.SendAsync(request,ct))
                {
                    if((allowConflict&&response.StatusCode==HttpStatusCode.Conflict)||(allowMissing&&response.StatusCode==HttpStatusCode.NotFound))return null;
                    response.EnsureSuccessStatusCode();
                    var result=JsonUtility.FromJson<T>(await response.Content.ReadAsStringAsync());
                    if(result==null)throw new InvalidOperationException("Empty API response.");
                    return result;
                }
            }
        }
        public void Dispose(){accessToken=null;refreshToken=null;http.Dispose();}
    }
}
