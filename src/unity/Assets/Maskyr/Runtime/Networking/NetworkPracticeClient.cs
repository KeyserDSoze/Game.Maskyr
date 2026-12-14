using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maskyr.Art;
using Maskyr.Gameplay;
using Maskyr.Localization;
using Maskyr.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Maskyr.Networking
{
    // Separate flat network preview, not the offline Deathmatch scene.
    // Unity main-thread continuations own presentation; no local authority or XP.
    public sealed class NetworkPracticeClient : MonoBehaviour
    {
        [SerializeField] private int apiPort=8080,identityPort=8081,harnessPort=8090;
        [SerializeField] private FollowCamera follow;
        [SerializeField] private GameObject courtyardArt,flatFloor;
        [SerializeField] private Material smokeMaterial,avatarMaterial;
        [SerializeField] private AvatarMaterialPalette avatarPalette;
        private sealed class Remote
        {
            public GameObject Actor;
            public AvatarPresentation Avatar;
            public Vector3 Start,Target;
            public Quaternion StartRotation,Rotation;
            public SnapshotPoseInterval Interval;
            public bool Visible;
            public float Speed;
            public readonly StepCadence Cadence=new();
        }
        private readonly Dictionary<int,Remote> remotes=new();
        private CancellationTokenSource active;
        private ClientWebSocket socket;
        private bool disposed,pendingStrike;
        private int sequence,pendingAbility;
        private SocialBlendHint socialBlend=SocialBlendHint.Unavailable;
        private NetworkEffects effects;
        private SpatialFootsteps footsteps;
        private ProfilePanel profilePanel;
        private LobbyPanel lobbyPanel;
        private ClientSettingsPanel preferences;
        private bool showSettings,rankedOptIn,rankedReconnectOptIn,rankedSession,inviteSubmitted;
        private bool rankedQueueBusy,rankedQueueTouched;
        private int rankedQueueAction;
        private string rankedQueueState="idle";
        private string invitePlayer="",inviteMatch="",inviteTicket="",inviteError="";
        private MatchHistoryItem rankedReceipt;
        private RankedRatingChangeMessage ratingChange;
        private ProgressionMessage refreshedProfile;
        private string[] newUnlocks=Array.Empty<string>();
        private float hudScale=1;
        private SnapshotMessage latest;
        private string locale,state="network-idle";
        private string selectedMode=PracticeModeCatalog.Deathmatch,assignedMode=PracticeModeCatalog.Deathmatch;
        public void Configure(FollowCamera camera)=>follow=camera;
        public void Configure(FollowCamera camera,GameObject art,GameObject floor,Material smoke,Material avatar)
        {follow=camera;courtyardArt=art;flatFloor=floor;smokeMaterial=smoke;avatarMaterial=avatar;}
        public void ConfigurePalette(AvatarMaterialPalette palette)=>avatarPalette=palette;
        private void Awake()
        {
            // Four local desktop windows must continue receiving snapshots while unfocused.
            Application.runInBackground=true;
            rankedOptIn=(Application.isEditor||Debug.isDebugBuild)&&Array.IndexOf(Environment.GetCommandLineArgs(),"-maskyr-ranked-local")>=0;
            rankedReconnectOptIn=rankedOptIn&&Array.IndexOf(Environment.GetCommandLineArgs(),"-maskyr-ranked-reconnect")>=0;
            effects=gameObject.AddComponent<NetworkEffects>();
            footsteps=gameObject.AddComponent<SpatialFootsteps>();
            effects.Configure(courtyardArt,flatFloor,smokeMaterial);
            effects.SetMap(ArenaLayout.Flat);
            preferences=new ClientSettingsPanel(Application.systemLanguage==SystemLanguage.Italian?"it":"en");
            locale=preferences.Value.Locale;
        }

        private void Begin(bool ranked=false)
        {
            if(active!=null||ranked&&!rankedOptIn)return;
            rankedSession=ranked;
            rankedReceipt=null;ratingChange=null;refreshedProfile=null;newUnlocks=Array.Empty<string>();
            invitePlayer=inviteMatch=inviteTicket=inviteError="";inviteSubmitted=false;
            rankedQueueState="idle";rankedQueueAction=0;rankedQueueBusy=rankedQueueTouched=false;
            showSettings=false;
            ClearActors();
            latest=null;socialBlend=SocialBlendHint.Unavailable;sequence=0;pendingStrike=false;pendingAbility=0;
            effects.Clear();footsteps.Clear();
            active=new CancellationTokenSource();
            _=Run(active);
        }

        private async Task Run(CancellationTokenSource operation)
        {
            var ct=operation.Token;
            LocalControlPlane control=null;
            string token=null;
            bool assigned=false;
            string requestedMode=selectedMode;
            try
            {
                control=new LocalControlPlane(apiPort,identityPort);
                state="network-login";
                token=await control.SignInAsync(Application.OpenURL,ct);
                ct.ThrowIfCancellationRequested();
                var playerId=await control.PlayerIdAsync(token,ct);
                var saved=await control.LoadoutAsync(token,ct);
                var profile=await control.ProgressionAsync(token,ct);
                var history=await control.HistoryAsync(token,ct);
                var statistics=await control.StatisticsAsync(token,ct);
                var season=await control.SeasonAsync(token,ct);
                var seasons=await control.SeasonHistoryAsync(token,ct);
                RankedRatingMessage rating=null;
                RankedRatingStandingMessage standing=null;
                RankedRatingHistoryMessage ratingHistory=null;
                try
                {
                    standing=await control.RatingStandingAsync(token,ct);
                    if(standing==null)rating=await control.RatingAsync(token,ct);
                }
                catch(Exception error) when(!ct.IsCancellationRequested&&
                    (error is HttpRequestException||error is IOException||error is OperationCanceledException||error is InvalidOperationException||error is ArgumentException))
                { /* Rating is an optional profile projection, not admission authority. */ }
                try{ratingHistory=await control.RatingHistoryAsync(token,20,null,ct);}
                catch(Exception error) when(!ct.IsCancellationRequested&&
                    (error is HttpRequestException||error is IOException||error is OperationCanceledException||error is InvalidOperationException||error is ArgumentException))
                { /* Archive is optional; do not block play. */ }
                profilePanel=new ProfilePanel(profile,saved,history,statistics,season,seasons,rankedSession,rating,standing,ratingHistory);
                state="network-profile";
                while(!profilePanel.Confirmed)await Task.Delay(100,ct);
                await control.SaveLoadoutAsync(token,profilePanel.Selection,ct);
                profilePanel=null;
                if(rankedSession)
                {
                    assigned=true; // Never touch the practice queue/lobby in the ranked path.
                    await RunRanked(control,token,playerId,profile,ct);
                    return;
                }
                var view=await ChooseLobbyOrQueue(control,token,requestedMode,ct);
                if(view.state=="busy"){state="network-busy";return;}
                if(view.state!="assigned")state="network-queued";
                var heartbeat=DateTime.UtcNow;
                while(view.state!="assigned")
                {
                    if(view.state=="busy"){state="network-busy";return;}
                    if(view.state!="queued"&&view.state!="idle")throw new InvalidDataException("Unexpected queue state.");
                    await Task.Delay(1000,ct);
                    if(view.state=="idle"||DateTime.UtcNow-heartbeat>=TimeSpan.FromSeconds(30))
                    {view=await control.JoinAsync(token,ct,requestedMode);heartbeat=DateTime.UtcNow;}
                    else view=await control.ViewAsync(token,ct);
                }
                assigned=true;
                assignedMode=SnapshotValidation.Mode(view.mode);
                if(!Guid.TryParse(view.matchId,out var match)||harnessPort<1||harnessPort>65535)
                    throw new InvalidDataException("Invalid match allocation.");
                var ticket=view.admitted?await control.ResumeAsync(token,view.matchId,ct):await control.TicketAsync(token,ct);
                if(ticket==null){state="network-aborted";return;}
                state=view.admitted?"network-reconnecting":"network-connecting";
                bool mayResume=view.admitted;
                while(true)
                {
                    if(!Guid.TryParse(ticket.matchId,out var ticketMatch)||match!=ticketMatch||
                        string.IsNullOrEmpty(ticket.token)||ticket.token.Length!=64)
                        throw new InvalidDataException("Invalid match ticket.");
                    try{await RunConnection(match,ticket.token,ct);}
                    catch(Exception error) when(!ct.IsCancellationRequested&&
                        (error is WebSocketException||error is IOException&&!(error is InvalidDataException)||error is OperationCanceledException))
                    {
                        // Only recover a previously running room. Never retry protocol violations.
                        if(latest==null&&!mayResume)throw;
                    }
                    if(state=="network-finished"||state=="network-aborted"||ct.IsCancellationRequested)break;
                    mayResume=mayResume||latest?.state=="running";
                    if(!mayResume){state="network-aborted";break;}
                    state="network-reconnecting";pendingStrike=false;pendingAbility=0;
                    using(var resume=CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        resume.CancelAfter(TimeSpan.FromSeconds(10));
                        try
                        {
                            await Task.Delay(350,resume.Token);
                            ticket=await control.ResumeAsync(token,view.matchId,resume.Token);
                            if(ticket==null){state="network-aborted";break;}
                        }
                        catch(OperationCanceledException) when(!ct.IsCancellationRequested)
                        {state="network-aborted";break;}
                    }
                    // One bounded reconnection attempt per disconnect; if handshake fails before
                    // a fresh running snapshot, do not renew tickets in an unbounded loop.
                    if(!Guid.TryParse(ticket.matchId,out var resumedMatch)||resumedMatch!=match||
                        string.IsNullOrEmpty(ticket.token)||ticket.token.Length!=64)
                        throw new InvalidDataException("Invalid resume ticket.");
                    await RunConnection(match,ticket.token,ct);
                    if(state!="network-finished"&&state!="network-aborted")
                        state=ct.IsCancellationRequested?"network-cancelled":"network-aborted";
                    break;
                }
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested){state="network-cancelled";}
            catch(Exception){state=ct.IsCancellationRequested?"network-cancelled":"network-error";}
            finally
            {
                socket=null;
                profilePanel=null;lobbyPanel=null;
                inviteTicket=inviteMatch=invitePlayer=inviteError="";inviteSubmitted=false;
                if(!disposed&&!rankedSession&&!assigned&&control!=null&&token!=null)
                {
                    using(var leave=new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                        try{await control.LeaveLobbyAsync(token,leave.Token);await control.CancelQueueAsync(token,leave.Token);}catch(Exception){ }
                }
                if(rankedSession&&rankedQueueTouched&&control!=null&&token!=null)
                {
                    using(var leave=new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                        try{await control.LeaveRankedQueueAsync(token,leave.Token);}catch(Exception){ }
                }
                rankedQueueTouched=rankedQueueBusy=false;rankedQueueAction=0;
                control?.Dispose();
                operation.Dispose();
                if(active==operation)active=null;
            }
        }

        private async Task RunRanked(LocalControlPlane control,string token,string playerId,ProgressionMessage before,CancellationToken ct)
        {
            assignedMode=PracticeModeCatalog.Deathmatch;
            invitePlayer=playerId;
            state="network-ranked-invite";
            Guid match=Guid.Empty;
            string ticket=null;
            var nextPoll=DateTime.UtcNow;
            var nextRenew=DateTime.UtcNow.AddSeconds(25);
            while(true)
            {
                while(!inviteSubmitted)
                {
                    ct.ThrowIfCancellationRequested();
                    int action=rankedQueueAction;rankedQueueAction=0;
                    var now=DateTime.UtcNow;
                    if(action!=0||now>=nextPoll)
                    {
                        rankedQueueBusy=true;
                        try
                        {
                            if(action==2)
                            {
                                await control.LeaveRankedQueueAsync(token,ct);
                                rankedQueueTouched=false;
                            }
                            bool renew=action==1||(action==0&&rankedQueueState=="queued"&&now>=nextRenew);
                            if(renew)rankedQueueTouched=true;
                            var status=await control.RankedQueueAsync(token,renew,ct);
                            rankedQueueState=status.state;
                            if(status.state=="queued")rankedQueueTouched=true;
                            else if(status.state=="reserved"||status.state=="idle"||status.state=="limited"||status.state=="full")
                                rankedQueueTouched=false;
                            if(renew)nextRenew=DateTime.UtcNow.AddSeconds(25);
                            nextPoll=DateTime.UtcNow.AddSeconds(status.state=="queued"||status.state=="reserved"?2:5);
                            if(status.state=="reserved"&&!inviteSubmitted)
                            {
                                var delivered=await control.ClaimRankedTicketAsync(token,ct);
                                if(delivered!=null)
                                {
                                    // Same preflight and socket path as the manual invitation.
                                    inviteMatch=delivered.matchId;inviteTicket=delivered.token;
                                    inviteSubmitted=true;
                                }
                            }
                        }
                        catch(Exception error) when(!ct.IsCancellationRequested&&
                            (error is HttpRequestException||error is IOException||error is OperationCanceledException||error is InvalidOperationException||error is ArgumentException))
                        {
                            rankedQueueState="unavailable";
                            nextPoll=DateTime.UtcNow.AddSeconds(5);
                        }
                        finally{rankedQueueBusy=false;}
                    }
                    if(!inviteSubmitted)await Task.Delay(100,ct);
                }
                ct.ThrowIfCancellationRequested();
                inviteSubmitted=false;
                string requestedMatch=inviteMatch.Trim();
                ticket=inviteTicket.Trim();inviteTicket="";
                if(!SnapshotValidation.ValidRankedInvitation(requestedMatch,ticket))
                {inviteError="ranked-invite-invalid";ticket=null;continue;}
                match=Guid.ParseExact(requestedMatch,"D");
                state="network-ranked-checking";
                if(await control.CheckRankedInvitationAsync(token,match,ticket,ct))
                {rankedQueueTouched=false;break;}
                ticket=null;inviteError="ranked-invite-rejected";state="network-ranked-invite";
            }
            inviteMatch=invitePlayer=inviteError="";
            state="network-connecting";
            bool recoverable=true;
            try{await RunConnection(match,ticket,ct,true);}
            catch(Exception error) when(!ct.IsCancellationRequested&&
                (error is WebSocketException||error is IOException||error is HttpRequestException||error is OperationCanceledException))
            {
                // Protocol errors must not be retried. Missing terminal frames are
                // not evidence of failed settlement.
                recoverable=!(error is InvalidDataException);
            }
            finally{ticket=null;}
            ct.ThrowIfCancellationRequested();
            if(rankedReconnectOptIn&&recoverable&&state=="network-running"&&latest?.state=="running")
                await TryRankedResume(control,token,match,ct);
            ct.ThrowIfCancellationRequested();
            bool aborted=state=="network-aborted";
            if(!aborted)state="network-ranked-receipt";
            for(int attempt=0;attempt<3;attempt++)
            {
                try{rankedReceipt=await control.RankedReceiptAsync(token,match,ct);}
                catch(Exception error) when(!ct.IsCancellationRequested&&
                    (error is HttpRequestException||error is OperationCanceledException||error is IOException||error is InvalidOperationException||error is ArgumentException))
                { /* An unavailable or malformed receipt must not invent a result. */ }
                if(rankedReceipt!=null)break;
                if(attempt<2)await Task.Delay(750*(attempt+1),ct);
            }
            if(rankedReceipt==null)
            {
                state=aborted?"network-aborted":"network-unconfirmed";return;
            }
            state=rankedReceipt.state=="completed"?"network-finished":"network-aborted";
            if(rankedReceipt.state=="completed")
            {
                try{ratingChange=await control.RatingChangeAsync(token,match,ct);}
                catch(Exception error) when(!ct.IsCancellationRequested&&
                    (error is HttpRequestException||error is IOException||error is OperationCanceledException||error is InvalidOperationException||error is ArgumentException))
                { /* Never infer a change from the socket or current rating. */ }
            }
            try
            {
                var current=await control.ProgressionAsync(token,ct);
                if(current!=null&&current.level>=1&&current.totalXp>=0&&
                    current.unlockedCharacters!=null&&current.unlockedSkills!=null)
                {
                    refreshedProfile=current;
                    var previous=(before.unlockedCharacters??Array.Empty<string>()).Concat(before.unlockedSkills??Array.Empty<string>());
                    newUnlocks=current.unlockedCharacters.Concat(current.unlockedSkills)
                        .Except(previous,StringComparer.Ordinal).Where(id=>!string.IsNullOrEmpty(id)).Take(12).ToArray();
                }
            }
            catch(Exception error) when(!ct.IsCancellationRequested&&
                (error is HttpRequestException||error is OperationCanceledException||error is IOException||error is InvalidOperationException||error is ArgumentException))
            { /* Durable receipt still valid if profile refresh is unavailable. */ }
        }

        private async Task TryRankedResume(LocalControlPlane control,string token,Guid match,CancellationToken ct)
        {
            state="network-ranked-reconnecting";
            pendingStrike=false;pendingAbility=0;
            TicketMessage ticket=null;
            // Keep the 15-second room deadline authoritative. Reserve time for
            // the socket handshake rather than continually rotating tickets.
            using(var claim=CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                claim.CancelAfter(TimeSpan.FromSeconds(9));
                try
                {
                    while(ticket==null)
                    {
                        await Task.Delay(350,claim.Token);
                        ticket=await control.ClaimRankedResumeAsync(token,match,claim.Token);
                    }
                }
                catch(Exception error) when(!ct.IsCancellationRequested&&
                    (error is HttpRequestException||error is IOException||error is OperationCanceledException||error is InvalidOperationException||error is ArgumentException))
                {return;}
            }
            // One same-process attempt. Never reset sequence, own
            // entity, cooldowns or equipped mask. The socket validates the pin.
            try{await RunConnection(match,ticket.token,ct,true);}
            catch(Exception error) when(!ct.IsCancellationRequested&&
                (error is WebSocketException||error is IOException||error is OperationCanceledException))
            { /* Exact durable receipt remains the only outcome authority. */ }
            finally{ticket=null;}
        }

        private async Task RunConnection(Guid match,string ticket,CancellationToken ct,bool ranked=false)
        {
            using(var connection=new ClientWebSocket())
            using(var session=CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                socket=connection;connection.Options.Proxy=null;
                using(var connect=CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    connect.CancelAfter(TimeSpan.FromSeconds(5));
                    if(harnessPort<1||harnessPort>65535)throw new InvalidDataException("Invalid local harness port.");
                    await connection.ConnectAsync(new Uri("ws://127.0.0.1:"+harnessPort+(ranked?"/ranked/match/":"/match/")+match),connect.Token);
                    await Send(connection,new HelloMessage{ticket=ticket},connect.Token);
                }
                var read=Read(connection,session.Token,state=="network-reconnecting");
                var write=Write(connection,session.Token);
                var completed=await Task.WhenAny(read,write);
                session.Cancel();
                try{await completed;}
                finally
                {
                    try{await Task.WhenAll(read,write);}
                    catch(OperationCanceledException) when(session.IsCancellationRequested){}
                    socket=null;
                }
            }
        }

        private async Task<QueueMessage> ChooseLobbyOrQueue(LocalControlPlane control,string token,string mode,CancellationToken ct)
        {
            var queue=await control.ViewAsync(token,ct);
            if(queue.state=="assigned"||queue.state=="busy")return queue;
            if(queue.state=="queued")return await control.JoinAsync(token,ct,mode);
            lobbyPanel=new LobbyPanel();
            state="network-lobby";
            var lastPoll=DateTime.MinValue;
            while(true)
            {
                ct.ThrowIfCancellationRequested();
                if(DateTime.UtcNow-lastPoll>=TimeSpan.FromSeconds(1))
                {
                    // Read lobby first: allocation deletes it atomically; then observe queue assignment.
                    var status=await control.LobbyAsync(token,ct);
                    if(status.state!="idle"&&status.state!="lobby"|| (status.state=="lobby")!=(status.lobby!=null))
                        throw new InvalidDataException("Invalid lobby status.");
                    lobbyPanel.SetLobby(status.lobby);
                    queue=await control.ViewAsync(token,ct);
                    if(queue.state=="assigned"||queue.state=="busy"){lobbyPanel=null;return queue;}
                    lastPoll=DateTime.UtcNow;
                }
                var action=lobbyPanel.TakeAction();
                if(action!=LobbyAction.None)
                {
                    lobbyPanel.Busy=true;
                    switch(action)
                    {
                        case LobbyAction.PublicQueue:
                            queue=await control.JoinAsync(token,ct,mode);
                            lobbyPanel=null;return queue;
                        case LobbyAction.Create:
                            var created=await control.CreateLobbyAsync(token,mode,ct);
                            if(created==null)lobbyPanel.SetError("lobby-unavailable");
                            else lobbyPanel.SetLobby(created.lobby,created.inviteCode);
                            break;
                        case LobbyAction.Join:
                            var joined=await control.JoinLobbyAsync(token,lobbyPanel.Input,ct);
                            if(joined==null)lobbyPanel.SetError("lobby-unavailable");
                            else lobbyPanel.SetLobby(joined);
                            break;
                        case LobbyAction.Start:
                            queue=await control.StartLobbyAsync(token,ct);
                            if(queue!=null&&queue.state=="assigned"){lobbyPanel=null;return queue;}
                            lobbyPanel.SetError("lobby-not-ready");
                            break;
                        case LobbyAction.Leave:
                            await control.LeaveLobbyAsync(token,ct);
                            lobbyPanel.SetLobby(null);
                            break;
                    }
                    lobbyPanel.Busy=false;
                    lastPoll=DateTime.MinValue;
                }
                await Task.Delay(100,ct);
            }
        }

        private async Task Read(ClientWebSocket connection,CancellationToken ct,bool allowInitialAcknowledgement)
        {
            var buffer=new byte[65536];
            while(!ct.IsCancellationRequested)
            {
                int used=0;
                WebSocketReceiveResult result;
                do
                {
                    if(used==buffer.Length)throw new InvalidDataException("Snapshot too large.");
                    result=await connection.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),ct);
                    if(result.MessageType==WebSocketMessageType.Close)return;
                    if(result.MessageType!=WebSocketMessageType.Text)throw new InvalidDataException("Invalid frame.");
                    used+=result.Count;
                }while(!result.EndOfMessage);
                ct.ThrowIfCancellationRequested();
                var frame=JsonUtility.FromJson<SnapshotMessage>(Encoding.UTF8.GetString(buffer,0,used));
                if(frame==null||frame.version!=1||frame.tick<0||frame.remainingMs<0)
                    throw new InvalidDataException("Invalid protocol.");
                SnapshotValidation.ValidateEffects(frame);
                SnapshotValidation.ValidateMode(frame,assignedMode);
                var seen=SnapshotValidation.ValidateObservation(latest,frame,rankedSession,sequence,allowInitialAcknowledgement);
                if(frame.state=="waiting"){state="network-waiting";continue;}
                if(seen.Count>0)
                {
                    Apply(frame,seen,allowInitialAcknowledgement);
                    allowInitialAcknowledgement=false;
                }
                else if(frame.state=="aborted")FreezeActors();
                state=rankedSession&&(frame.state=="finished"||frame.state=="unconfirmed")?
                    "network-ranked-receipt":"network-"+frame.state;
                if(frame.state!="running"&&frame.state!="settling")return;
            }
        }

        private async Task Write(ClientWebSocket connection,CancellationToken ct)
        {
            while(!ct.IsCancellationRequested)
            {
                await Task.Delay(33,ct);
                if(state!="network-running"||latest?.self==null||!latest.self.alive)
                {
                    pendingStrike=false;pendingAbility=0;
                    continue;
                }
                var keyboard=Keyboard.current;
                var axis=Vector2.zero;
                if(keyboard!=null)
                {
                    axis.x=(keyboard.dKey.isPressed?1:0)-(keyboard.aKey.isPressed?1:0);
                    axis.y=(keyboard.wKey.isPressed?1:0)-(keyboard.sKey.isPressed?1:0);
                    axis=Vector2.ClampMagnitude(axis,1);
                    if(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed)axis*=.5f;
                }
                if(Gamepad.current!=null&&Gamepad.current.leftStick.ReadValue().sqrMagnitude>axis.sqrMagnitude)
                    axis=Gamepad.current.leftStick.ReadValue();
                if(!Application.isFocused||showSettings){axis=Vector2.zero;pendingStrike=false;pendingAbility=0;}
                bool runner=assignedMode==PracticeModeCatalog.Manhunt&&latest?.self!=null&&!latest.self.hunter;
                bool strike=pendingStrike&&!runner;pendingStrike=false;
                int ability=pendingAbility;pendingAbility=0;
                if(runner&&ability==6)ability=0;
                if(rankedSession&&ability!=0&&(latest?.self==null||!ArenaLoadout.Allows(latest.self.equippedMask,ability)))ability=0;
                var command=SnapshotValidation.NextInput(sequence,latest.self.acknowledgedSequence,axis.x,axis.y,strike,ability);
                if(command==null)continue;
                sequence=command.sequence;
                await Send(connection,command,ct);
            }
        }
        private static Task Send(ClientWebSocket connection,object message,CancellationToken ct)
        {
            var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
            return connection.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
        }

        private void Apply(SnapshotMessage frame,HashSet<int> seen,bool resetPose)
        {
            if(disposed)return;
            sequence=Math.Max(sequence,frame.self.acknowledgedSequence);
            if(!frame.self.alive){pendingStrike=false;pendingAbility=0;}
            int gap=latest==null?0:frame.tick-latest.tick;
            foreach(var e in frame.entities)
            {
                var point=new Vector3(e.x,1,e.z);
                var facing=new Vector3(e.facingX,0,e.facingZ);
                var rotation=facing.sqrMagnitude>.0001f?Quaternion.LookRotation(facing):Quaternion.identity;
                bool initial=!remotes.TryGetValue(e.entityId,out var remote);
                if(initial)
                {
                    var actor=new GameObject("Network avatar");
                    actor.transform.SetParent(transform,false);
                    actor.transform.SetPositionAndRotation(point,rotation);
                    actor.AddComponent<PlayerMotor>();
                    actor.GetComponent<CharacterController>().enabled=false;
                    var avatar=actor.AddComponent<AvatarPresentation>();
                    avatar.SetAnimationIdentity(e.entityId);
                    avatar.ConfigureMaterial(avatarMaterial);
                    avatar.ConfigurePalette(avatarPalette);
                    remote=new Remote{Actor=actor,Avatar=avatar,Visible=e.visible};
                    remotes.Add(e.entityId,remote);
                }
                bool discontinuity=SnapshotPoseInterval.ShouldSnap(gap,(remote.Target-point).sqrMagnitude,
                    initial||resetPose||frame.state!="running"||remote.Visible!=e.visible);
                var pose=remote.Actor.transform;
                if(discontinuity)
                {
                    pose.SetPositionAndRotation(point,rotation);
                    remote.Start=remote.Target=point;remote.StartRotation=remote.Rotation=rotation;
                    remote.Interval.Snap();remote.Cadence.Reset();
                }
                else if(gap>0)
                {
                    remote.Start=pose.position;remote.StartRotation=pose.rotation;
                    remote.Target=point;remote.Rotation=rotation;remote.Interval.Begin(gap);
                }
                remote.Visible=e.visible;remote.Speed=e.speed;
                remote.Avatar.SetArchetype(e.appearance);
                remote.Avatar.SetReplicatedState(e.speed,e.visible);
                if(discontinuity)remote.Avatar.ResetVisualMotion();
                if(e.entityId==frame.self.entityId&&follow)follow.SetTarget(remote.Actor.transform);
            }
            var removed=new List<int>();
            foreach(var pair in remotes)if(!seen.Contains(pair.Key)){Destroy(pair.Value.Actor);removed.Add(pair.Key);}
            foreach(int id in removed)remotes.Remove(id);
            effects.SetMap(SnapshotValidation.Map(frame.map));
            effects.Apply(frame.smoke);
            effects.ApplyCrowdAmbience(frame.entities,frame.state=="running");
            socialBlend=!rankedSession&&frame.state=="running"&&frame.self.alive?
                SocialBlendRules.Observe(frame.self.entityId,frame.entities.Select(e=>new ArenaEntity(e.entityId,e.appearance,
                    e.x,e.z,e.facingX,e.facingZ,e.speed,e.visible)).ToArray()):SocialBlendHint.Unavailable;
            latest=frame;
        }

        private void Update()
        {
            if(state=="network-running"&&latest?.self!=null&&latest.self.alive&&Application.isFocused&&!showSettings)
            {
                var keyboard=Keyboard.current;
                if(pendingAbility==0&&keyboard!=null)
                {
                    if(keyboard.qKey.wasPressedThisFrame)pendingAbility=1;
                    else if(keyboard.fKey.wasPressedThisFrame)pendingAbility=2;
                    else
                    {
                        var keys=new[]{keyboard.digit1Key,keyboard.digit2Key,keyboard.digit3Key,keyboard.digit4Key,
                            keyboard.digit5Key,keyboard.digit6Key,keyboard.digit7Key,keyboard.digit8Key};
                        for(int i=0;i<keys.Length;i++)
                            if(keys[i].wasPressedThisFrame){pendingAbility=i+1;break;}
                    }
                }
                pendingStrike|=(Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame)||
                    (Gamepad.current!=null&&Gamepad.current.buttonWest.wasPressedThisFrame);
            }
            float dt=Time.unscaledDeltaTime;
            var listener=follow?follow.transform:null;
            foreach(var pair in remotes)
            {
                var remote=pair.Value;
                var t=remote.Actor.transform;
                var before=t.position;
                float factor=remote.Interval.Advance(dt);
                t.position=Vector3.Lerp(remote.Start,remote.Target,factor);
                t.rotation=Quaternion.Slerp(remote.StartRotation,remote.Rotation,factor);
                bool audible=remote.Visible&&state=="network-running"&&remote.Speed>.05f;
                if(remote.Cadence.Advance(Vector3.Distance(before,t.position),audible)&&listener)
                    footsteps.Request(t.position-Vector3.up*.85f,listener.position,remote.Speed,pair.Key);
            }
            footsteps.Flush();
        }

        private void OnGUI()
        {
            if(preferences==null)return;
            var previous=GUI.matrix;var previousColor=GUI.color;var previousBackground=GUI.backgroundColor;
            hudScale=Mathf.Max(.1f,Mathf.Min(Mathf.Clamp(Screen.height/720f,.5f,1.5f)*preferences.Value.UiScale,
                Screen.width/680f,Screen.height/520f));
            GUI.matrix=Matrix4x4.Scale(new Vector3(hudScale,hudScale,1));
            try
            {
                if(preferences.Value.HighContrast)
                {
                    GUI.DrawTexture(new Rect(12,12,660,showSettings?425:450),Texture2D.blackTexture);
                    GUI.color=Color.white;GUI.backgroundColor=Color.white;
                }
                DrawHud();
            }
            finally{GUI.matrix=previous;GUI.color=previousColor;GUI.backgroundColor=previousBackground;}
        }
        private void DrawHud()
        {
            GUI.Label(new Rect(20,20,650,25),"MASKYR — "+LocalText.Get("network-title",locale));
            string displayState=rankedSession&&(state=="network-running"||state=="network-finished"||state=="network-aborted"||state=="network-idle")
                ?"ranked-"+state.Substring("network-".Length):state;
            GUI.Label(new Rect(20,48,650,25),LocalText.Get(displayState,locale));
            if(active==null)
            {
                if(GUI.Button(new Rect(20,78,260,32),LocalText.Get("network-start",locale)))Begin();
                if(rankedOptIn&&latest==null&&rankedReceipt==null&&!(rankedSession&&(state=="network-aborted"||state=="network-unconfirmed"||state=="network-finished"))&&GUI.Button(new Rect(20,218,360,32),LocalText.Get("ranked-local-start",locale)))Begin(true);
            }
            else if(GUI.Button(new Rect(20,78,260,32),LocalText.Get("network-cancel",locale)))active.Cancel();
            if(GUI.Button(new Rect(290,78,50,32),"EN")){preferences.SetLocale("en");locale=preferences.Value.Locale;}
            if(GUI.Button(new Rect(346,78,50,32),"IT")){preferences.SetLocale("it");locale=preferences.Value.Locale;}
            if(GUI.Button(new Rect(402,78,148,32),LocalText.Get(showSettings?"settings-close":"settings-title",locale)))
                showSettings=!showSettings;
            if(showSettings){preferences.Draw();return;}
            if(active==null&&latest==null&&rankedReceipt==null&&!(rankedSession&&(state=="network-aborted"||state=="network-unconfirmed"||state=="network-finished")))
            {
                GUI.Label(new Rect(20,120,650,24),LocalText.Get("mode-select",locale));
                var modes=new[]{PracticeModeCatalog.Deathmatch,PracticeModeCatalog.Wanted,PracticeModeCatalog.Assassinate,PracticeModeCatalog.Manhunt};
                for(int i=0;i<modes.Length;i++)
                {
                    if(GUI.Button(new Rect(20+i*160,148,155,32),(selectedMode==modes[i]?"* ":"")+LocalText.Get("mode-"+modes[i],locale)))
                        selectedMode=modes[i];
                }
                GUI.Label(new Rect(20,188,650,28),LocalText.Get("mode-info-"+selectedMode,locale));
            }
            if(state=="network-ranked-invite"){DrawRankedInvitation();return;}
            if(rankedSession&&(state=="network-finished"||state=="network-aborted"||state=="network-unconfirmed"||state=="network-ranked-receipt"))
            {DrawRankedResult();return;}
            if(state=="network-profile"&&profilePanel!=null)profilePanel.Draw(locale);
            if(state=="network-lobby"&&lobbyPanel!=null)lobbyPanel.Draw(locale,selectedMode);
            if(latest!=null&&latest.self!=null)
            {
                var seconds=(latest.remainingMs+999)/1000;
                GUI.Label(new Rect(20,120,650,25),LocalText.Get("match-score",locale)+": "+latest.self.score+
                    " | "+LocalText.Get("match-time",locale)+": "+seconds/60+":"+(seconds%60).ToString("00"));
                string target=latest.self.targetAppearance<0?LocalText.Get("mode-free-target",locale):
                    LocalText.Get(AvatarCatalog.At(latest.self.targetAppearance).Id,locale);
                string renewal=assignedMode==PracticeModeCatalog.Wanted?" | "+LocalText.Get("mode-renewal",locale)+": "+
                    ((latest.self.contractRemainingMs+999)/1000)+"s":"";
                if(assignedMode==PracticeModeCatalog.Manhunt)
                {
                    long roundSeconds=(latest.self.roundRemainingMs+999)/1000;
                    target=LocalText.Get(latest.self.hunter?"manhunt-hunter":"manhunt-runner",locale)+" | "+
                        LocalText.Get("manhunt-team",locale)+" "+latest.self.team+" ("+latest.self.teamScore+") | "+
                        LocalText.Get("manhunt-round",locale)+" "+latest.self.round+"/2 "+roundSeconds/60+":"+(roundSeconds%60).ToString("00");
                }
                GUI.Label(new Rect(20,148,650,25),LocalText.Get("mode-"+assignedMode,locale)+" | "+target+renewal);
                GUI.Label(new Rect(20,176,650,25),LocalText.Get("network-controls",locale));
                DrawAbilities(latest.self);
                if(!rankedSession&&state=="network-running"&&socialBlend!=SocialBlendHint.Unavailable)
                    GUI.Label(new Rect(20,352,650,25),LocalText.Get("social-"+socialBlend.ToString().ToLowerInvariant(),locale));
                if(!rankedSession&&!string.IsNullOrEmpty(latest.outcome))
                    GUI.Label(new Rect(20,352,650,25),LocalText.Get("match-"+latest.outcome,locale));
                if(active==null&&GUI.Button(new Rect(20,385,260,32),LocalText.Get("mode-return",locale)))
                {latest=null;ClearActors();effects.Clear();footsteps.Clear();state="network-idle";}
            }
        }

        private void DrawRankedInvitation()
        {
            GUI.Box(new Rect(20,120,640,340),LocalText.Get("ranked-invite-title",locale));
            GUI.Label(new Rect(35,150,610,25),LocalText.Get("ranked-player-id",locale));
            GUI.Label(new Rect(35,176,410,25),invitePlayer);
            if(GUI.Button(new Rect(450,176,190,25),LocalText.Get("ranked-copy-id",locale)))
                GUIUtility.systemCopyBuffer=invitePlayer;
            GUI.Label(new Rect(35,210,610,25),LocalText.Get("ranked-match-id",locale));
            inviteMatch=GUI.TextField(new Rect(35,238,605,28),inviteMatch,36);
            GUI.Label(new Rect(35,272,610,25),LocalText.Get("ranked-ticket",locale));
            inviteTicket=GUI.PasswordField(new Rect(35,300,605,28),inviteTicket,'*',64);
            bool enabled=GUI.enabled;GUI.enabled=enabled&&!inviteSubmitted&&SnapshotValidation.ValidRankedInvitation(inviteMatch.Trim(),inviteTicket.Trim());
            if(GUI.Button(new Rect(35,338,605,32),LocalText.Get("ranked-invite-join",locale)))inviteSubmitted=true;
            GUI.enabled=enabled;
            GUI.Label(new Rect(35,376,610,25),LocalText.Get(string.IsNullOrEmpty(inviteError)?"ranked-invite-note":inviteError,locale));
            GUI.Label(new Rect(35,402,375,25),LocalText.Get("ranked-queue-"+rankedQueueState,locale));
            bool leaving=rankedQueueState=="queued"||rankedQueueTouched;
            GUI.enabled=enabled&&!rankedQueueBusy&&!inviteSubmitted&&rankedQueueAction==0&&
                (leaving||rankedQueueState!="reserved"&&rankedQueueState!="busy");
            if(GUI.Button(new Rect(414,400,226,28),LocalText.Get(leaving?"ranked-queue-leave":"ranked-queue-join",locale)))
                rankedQueueAction=leaving?2:1;
            GUI.enabled=enabled;
            GUI.Label(new Rect(35,432,610,25),LocalText.Get("ranked-queue-note",locale));
        }

        private void DrawRankedResult()
        {
            GUI.Box(new Rect(20,120,640,338),LocalText.Get("ranked-result-title",locale));
            if(rankedReceipt==null)
                GUI.Label(new Rect(35,155,610,28),LocalText.Get(state=="network-ranked-receipt"?"ranked-receipt-loading":
                    state=="network-aborted"?"ranked-abort-no-receipt":"ranked-receipt-missing",locale));
            else
            {
                var receipt=rankedReceipt;
                string result=receipt.state=="aborted"?"history-aborted":"history-"+receipt.outcome.ToLowerInvariant();
                GUI.Label(new Rect(35,155,610,28),LocalText.Get(result,locale)+
                    (receipt.hasScore?" | "+LocalText.Get("match-score",locale)+": "+receipt.score:""));
                GUI.Label(new Rect(35,190,310,28),LocalText.Get("ranked-earned-xp",locale)+": "+receipt.awardedXp);
                if(ratingChange!=null)
                    GUI.Label(new Rect(350,190,295,28),"MMR: "+ratingChange.before+" → "+ratingChange.after+
                        " ("+(ratingChange.delta>0?"+":"")+ratingChange.delta+")");
                else if(receipt.state=="completed")
                    GUI.Label(new Rect(350,190,295,28),LocalText.Get("rating-no-receipt",locale));
                if(receipt.hasTotalXpAfter)GUI.Label(new Rect(35,220,610,28),LocalText.Get("ranked-total-xp",locale)+": "+receipt.totalXpAfter);
                if(refreshedProfile!=null)
                {
                    GUI.Label(new Rect(35,252,610,28),LocalText.Get("profile-level",locale)+": "+refreshedProfile.level+" | XP: "+refreshedProfile.totalXp);
                    GUI.Label(new Rect(35,282,610,25),LocalText.Get("ranked-new-unlocks",locale));
                    for(int i=0;i<Math.Min(12,newUnlocks.Length);i++)
                        GUI.Label(new Rect(35+(i%3)*200,308+(i/3)*22,198,22),LocalText.Get(newUnlocks[i],locale));
                    if(newUnlocks.Length==0)GUI.Label(new Rect(35,308,610,25),LocalText.Get("ranked-no-unlocks",locale));
                }
            }
            if(active==null&&GUI.Button(new Rect(35,414,605,32),LocalText.Get("mode-return",locale)))
            {
                latest=null;rankedReceipt=null;ratingChange=null;refreshedProfile=null;newUnlocks=Array.Empty<string>();
                rankedSession=false;ClearActors();effects.Clear();footsteps.Clear();state="network-idle";
            }
        }

        private void DrawAbilities(PrivateMessage self)
        {
            var skills=self.skills;
            long[] times={self.disguiseCooldownMs,self.smokeCooldownMs,skills?.decoyCooldownMs??0,
                skills?.morphCooldownMs??0,skills?.revealCooldownMs??0,skills?.poisonCooldownMs??0,
                skills?.silenceCooldownMs??0,skills?.blinkCooldownMs??0};
            for(int i=0;i<ArenaSkillCatalog.Count;i++)
            {
                var rect=new Rect(20+(i%2)*210,204+(i/2)*28,205,26);
                bool equipped=!rankedSession||ArenaLoadout.Allows(self.equippedMask,i+1);
                GUI.Label(rect,(i+1)+"  "+LocalText.Get(ArenaSkillCatalog.Id(i+1),locale)+"  "+
                    (equipped?Cooldown(times[i]):LocalText.Get("ranked-not-equipped",locale)));
            }
            if(skills==null)return;
            if(skills.silenced)GUI.Label(new Rect(20,318,210,25),LocalText.Get("silence-active",locale));
            if(skills.poisoned)GUI.Label(new Rect(230,318,210,25),LocalText.Get("poison-active",locale));
            if(state!="network-running"||skills.revealedEntityId<=0||
                !remotes.TryGetValue(skills.revealedEntityId,out var target)||!target.Visible)return;
            var camera=Camera.main;
            if(!camera)return;
            var screen=camera.WorldToScreenPoint(target.Actor.transform.position+Vector3.up*1.25f);
            if(screen.z>0&&screen.x>=0&&screen.x<=Screen.width&&screen.y>=0&&screen.y<=Screen.height)
                GUI.Box(new Rect(screen.x/hudScale-60,(Screen.height-screen.y)/hudScale-28,120,28),LocalText.Get("revealed-target",locale));
        }

        private string Cooldown(long ms)=>ms>0?((ms+999)/1000)+"s":LocalText.Get("ready",locale);

        private void FreezeActors()
        {
            foreach(var remote in remotes.Values)
            {
                var pose=remote.Actor.transform;
                remote.Start=remote.Target=pose.position;
                remote.StartRotation=remote.Rotation=pose.rotation;
                remote.Interval.Snap();remote.Cadence.Reset();remote.Speed=0;
                remote.Avatar.SetReplicatedState(0,remote.Visible);
                remote.Avatar.ResetVisualMotion();
            }
            socialBlend=SocialBlendHint.Unavailable;
        }

        private void ClearActors()
        {
            foreach(var remote in remotes.Values)if(remote.Actor)Destroy(remote.Actor);
            remotes.Clear();
        }
        private void OnDestroy()
        {
            disposed=true;
            active?.Cancel();
            socket?.Abort();
            ClearActors();
        }
    }
}
