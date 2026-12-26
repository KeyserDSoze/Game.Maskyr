#pragma once
#include "MaskyrActivity.h"
#include "MaskyrCombatFx.h"
#include "MaskyrMovables.h"
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "GameFramework/GameModeBase.h"
#include "MaskyrPracticeWire.h"
#include "MaskyrVerticalWire.h"
#include "MaskyrPresentation.h"
#include "MaskyrSkeletalPose.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrFramePacer.h"
#include "MaskyrBodyMotion.h"
#include "MaskyrEdgeMoves.h"
#include "MaskyrHandContact.h"
#include "MaskyrPiazzaLife.h"
#include "MaskyrClientOptions.h"
#include "MaskyrArtStudy.h"
#include "MaskyrAudioStudy.h"
#include "MaskyrViewControls.h"
#include "MaskyrMenuState.h"
#include "MaskyrRoomState.h"
#include "MaskyrPrivateFeedback.h"
#include "MaskyrDoorMotion.h"
#include "MaskyrDaylight.h"
#include "Interfaces/IHttpRequest.h"
#include "Interfaces/IHttpResponse.h"
#include "MaskyrPracticeView.generated.h"

class APlayerController;
class FJsonObject;
class IWebSocket;
class UCameraComponent;
class UStaticMeshComponent;
class UMaterialInterface;
class UMaterialInstanceDynamic;
class UExponentialHeightFogComponent;
class AMaskyrStudyStage;
class APointLight;
class APostProcessVolume;
class ADirectionalLight;
class ASkyLight;
class SMaskyrSignIn;
class SMaskyrFriends;
// The request about a room that is on its way.
enum class EMaskyrRoomCall:uint8 {None,Create,Join,View,Settings,Start};

// Development-only native practice client. Never supplies authority or collision.
UCLASS()
class MASKYR_API AMaskyrPracticeView:public AActor
{
    GENERATED_BODY()
public:
    AMaskyrPracticeView();
    virtual void BeginPlay() override;
    virtual void Tick(float DeltaSeconds) override;
    virtual void EndPlay(const EEndPlayReason::Type Reason) override;
    const FString& DisplayStatus() const{return Status;}
    int32 StairCueHint() const;
    bool IsVerticalStudy() const{return bVertical;}
    bool IsGameMenu() const{return bGameMenu;}
    bool IsNativeGame() const{return bNativeGame;}
    bool IsOptionsOpen() const{return bOptionsOpen;}
    const FMaskyrClientOptions& ClientOptions() const{return Options;}
    float IncomingFraction() const{return VerticalLatest.IsSet()?IncomingCue.Fraction(VerticalLatest->Tick):0.f;}
    bool IsTrainingBusy() const{return TrainingRequest.IsValid();}
    int32 TrainingPaletteValue() const{return TrainingPalette;}
    const FString& TrainingCharacter() const{return VerticalCharacter;}
    int32 TrainingChoiceValue() const{return TrainingChoice;}
    int32 TrainingDifficultyValue() const{return TrainingDifficulty;}
    int32 TrainingModeValue() const{return TrainingMode;}
    double CameraYaw() const{return Controls.Yaw;}
    const FMaskyrTargetNotice& TargetNoticeCue() const{return TargetNotice;}
    // 0 none, 1 a pulley ready to kick, 2 one still hauling its weight back.
    int32 PulleyHint() const{return NearbyPulley>0?(bPulleyReady?1:2):0;}
    const FMaskyrTrainingResult* TrainingResult() const{return SoloResult.IsSet()?&SoloResult.GetValue():nullptr;}
    bool IsTrainingResultBusy() const{return TrainingResultRequest.IsValid();}
    bool CanRetryTrainingResult() const{return !ResultKey.IsEmpty()&&ResultAttempts<3&&!TrainingResultRequest.IsValid()&&!SoloResult.IsSet();}
    bool TrainingEnded() const{return bTerminal||bFailed;}
    bool CanRestartTraining() const{return bNativeGame&&bSoloTraining&&!bRoomMatch&&!bInMenu&&!bGameMenu;}
    bool InRoom() const{return !RoomTicket.IsEmpty();}
    bool IsRoomMatch() const{return bRoomMatch;}
    const FMaskyrRoomState* FriendsRoom() const{return Room.GetPtrOrNull();}
    const FMaskyrVerticalObservation* VerticalFrame() const{return !bFailed&&VerticalLatest.IsSet()?&VerticalLatest.GetValue():nullptr;}
    int32 NearbyTraversal() const{return NearbyLink;}
    // 0 none, 1 a shut window, 2 an open one. On a facade's window 3 and 4 the same from the room,
    // 5 and 6 from its sill outside, and 7 one locked for the night.
    int32 WindowHint() const{return NearbyWindow>0?bNearbyWindowLocked?7:
        (bFacadeWindows?(bWindowHang?5:3):1)+(bNearbyWindowOpen?1:0):0;}
    // 0 no door to work at hand, 1 a shut one, 2 an open one, 3 and 4 the same of a roof hatch.
    // 5 is a door locked for the night, seen from the street.
    int32 DoorHint() const{return NearbyDoor>0?bNearbyDoorLocked?5:(bNearbyHatch?3:1)+(bNearbyDoorOpen?1:0):0;}
    // When the shops and some palaces shut; never on a map without them.
    int32 ClosingTick() const{return EveningTick;}
    // Before a palace portal that a guard keeps.
    bool BeforeGuardedPortal() const{return bNearGuard;}
    bool AtWindowHang() const{return bWindowHang;}
    bool HasNearbyClimb() const{return NearbyClimbLink>0;}
    bool HasNearbyDrop() const{return NearbyDropLink>0;}
    // 0 none, 1 hanging from an edge, 2 standing on a rim that can be climbed down.
    int32 EdgeHint() const{return EdgeHintState;}
    bool HasDropStrikeHint() const{return bDropStrikeHint;}
    // 0 none, 1 an object is within reach, 2 the player is carrying one.
    int32 LooseHint() const{return bCarryingLoose?2:bLooseNearby?1:0;}
    // A place to rest: 0 none within reach, 1 a free seat, 2 sitting, 3 a free bed, 4 lying.
    int32 SeatHint() const{return SeatState;}
    // What is being said within earshot, whether it is the player saying it, and whether they may answer.
    const FString& ChatLine() const{return Chat.Line;}
    bool IsChatMine() const{return Chat.bMine;}
    bool HasChatChoices() const{return Chat.bChoices;}
    bool IsMainMenu() const{return bInMenu&&OverviewPose<0;}
    bool IsOverview() const{return OverviewPose>=0;}
    bool HasMainMenu() const{return bMenuMode;}
    // Before signing in, unless playing as a guest.
    bool IsStartScreen() const{return bMenuMode&&bInMenu&&OverviewPose<0&&!bGuest&&Menu.State==TEXT("signed-out");}
    // The tabbed home screen of the packaged game.
    bool IsHome() const{return bNativeGame&&bMenuMode&&bInMenu&&OverviewPose<0&&
        (bGuest?Menu.State==TEXT("signed-out"):Menu.State==TEXT("ready"));}
    bool IsGuest() const{return bGuest;}
    EMaskyrHomeTab HomeTab() const{return CurrentTab;}
    const FMaskyrMenuState& MenuView() const{return Menu;}
    const FString& SelectedMode() const{return MenuMode;}
    const TArray<FMaskyrFeedbackEvent>& PrivateFeedback() const{return Feedback;}
    bool IsLocalMenuOpen() const{return Controls.bMenu;}
    bool ShowDiagnostics() const{return Controls.bDiagnostics;}
    bool LockedScreenAnchor(FVector& World) const;
    bool HasTargetLock() const{return LockedId>0;}
    bool HasSocialCandidate() const{return SocialCandidate>0;}
    const FMaskyrScorePulse& ScoreFeedback() const{return ScorePulse;}
    bool HasStrikeHint() const{return bStrikeHint;}
    FString Diagnostics() const;
    const FMaskyrPracticeObservation* DisplayFrame() const{return !bFailed&&Latest.IsSet()?&Latest.GetValue():nullptr;}
private:
    struct FVisual
    {
        FVector Position=FVector::ZeroVector;
        FQuat Rotation=FQuat::Identity;
        FQuat TorsoLean=FQuat::Identity;
        FMaskyrGait Gait;
        FMaskyrWallFacing WallFacing;
        // Last limb targets relative to the body, so a released grip fades instead of snapping.
        FVector LimbOffsets[4]={FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector};
        // Where each hand and foot is on its way in the world, so a new hold is reached for.
        FVector LimbGoals[4]={FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector};
        float LimbWeights[4]={0.f,0.f,0.f,0.f};
        // Drawn displacement toward a wall; the simulated body does not move.
        FVector WallShift=FVector::ZeroVector;
        // Struck from behind: the fallen body turns away from the attacker.
        bool bFallAway=false;
        MaskyrPresentationMath::HeadingMotion BodyHeading;
        FMaskyrStrikePhase Strike;
        FMaskyrStepCadence Cadence;
        MaskyrPresentationMath::BodyMotion::Momentum Push;
        float Speed=0,RenderedSpeed=0,MotionSampleSpeed=0,MotionAge=0,SocialBlend=0,GestureBlend=0;
        // The exported edge this body hangs from, held while it still fits.
        int32 Ledge=-1;
        // The movement on a wall being drawn: its ends in metres, the ticks it takes and the ledges at
        // either end, looked up when first drawn (-2).
        MaskyrPresentationMath::BodyMotion::Travel WallMove=MaskyrPresentationMath::BodyMotion::Travel::None;
        FVector MoveFrom=FVector::ZeroVector,MoveTo=FVector::ZeroVector;
        int32 MoveStart=0,MoveTicks=1,MoveLeaves=-1,MoveReaches=-2;
        double NextTalk=0;
        bool bDetailed=false,bConversing=false,bWorking=false,bSwingPending=false,bPeakShaken=false,bDoorWalk=false,bStairWalk=false,bRouteJump=false;
        // Cosmetic only: a body that just vanished lies down for a moment where it fell.
        double GhostUntil=0,ImpactAt=-1;
        float YawRate=0,HeadYaw=0,FallSpeed=0;
        // Furniture this body stands at, and since when.
        MaskyrActivity::Kind Activity=MaskyrActivity::Kind::None;
        double ActivitySince=0;
        // The seat this body is on, whether it is their turn to talk, and how far the hips are back on it.
        int32 Seat=-1;
        bool bTalking=false;
        float SeatBlend=0;
        // The bed this body lies on or is getting out of, and how far into it.
        int32 Bed=-1,LastBed=-1;
        float LieBlend=0;
        FVector Start=FVector::ZeroVector,Target=FVector::ZeroVector;
        FQuat StartRotation=FQuat::Identity,TargetRotation=FQuat::Identity;
        float Elapsed=0,Duration=0;
        bool bVisible=false;
        int32 Appearance=-1;
    };
    UPROPERTY() TObjectPtr<UCameraComponent> Camera;
    UPROPERTY() TObjectPtr<AMaskyrStudyStage> Stage;
    UPROPERTY() TObjectPtr<AMaskyrAudioScene> Audio;
    UPROPERTY() TObjectPtr<APointLight> PreviewFill;
    TSharedPtr<IWebSocket> Socket;
    FHttpRequestPtr ReadyRequest,MenuRequest;
    FMaskyrMenuState Menu;
    FString MenuKey,MenuMode=TEXT("deathmatch"),ActiveMatch;
    int32 MenuPort=0,ProfileMatchPort=0;
    double NextMenu=0,ResumeDeadline=0;
    bool bMenuMode=false,bInMenu=false,bRanked=false,bResumePending=false,bResuming=false,bResumeAttempted=false;
    FString ReadyKey;
    int32 BrokerPort=0,MatchPort=0;
    double ReadyStarted=0,NextReady=0;
    bool bAwaitingTicket=false;
    TMap<int32,FVisual> Visuals;
    TArray<TWeakObjectPtr<AActor>> Lights;
    TWeakObjectPtr<APostProcessVolume> GradeVolume;
    float IndoorCover=0.f;
    void UpdateIndoorGrade(float DeltaSeconds);
    TWeakObjectPtr<ADirectionalLight> SunLight;
    TWeakObjectPtr<ASkyLight> SkyFill;
    // The sky of the moment (#350), and what it is painted on.
    MaskyrDaylight::Sky SkyNow=MaskyrDaylight::At(MaskyrDaylight::GoldenTick);
    int32 SkyStep=-1;
    TWeakObjectPtr<UExponentialHeightFogComponent> Haze;
    TWeakObjectPtr<UMaterialInstanceDynamic> SkyPaint;
    AActor* SpawnSkyDome();
    void UpdateSky();
    struct FLooseVisual
    {
        FString State;
        FVector LastCm=FVector::ZeroVector;
        double BrokeAt=-100;
        double FlightStart=0;
    };
    TMap<int32,FLooseVisual> LooseVisuals;
    bool bLooseNearby=false,bCarryingLoose=false;
    void RenderLoose(double Now);
    TOptional<FMaskyrPracticeObservation> Latest;
    FString Ticket,Mode,Status;
    FString BuiltMap;
    bool bVertical=false,bSocialCatalog=false,bSoloTraining=false;
    FString VerticalCharacter;
    bool bNativeGame=false,bGameMenu=false;
    int32 TrainingPalette=6,TrainingChoice=0,PreviewChoice=-1,TrainingDifficulty=1,TrainingMode=0;
    void UpdateTrainingPreview(double Now);
    FHttpRequestPtr TrainingRequest;
    FHttpRequestPtr TrainingLeaveRequest;
    bool bStartAfterLeave=false;
    FString PreviousTrainingMatch,PreviousTrainingTicket;
    void LeaveTraining();
    void OnTrainingLeave(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void GameMenuTick();
    void GameMenuKeys(APlayerController* PC);
    bool HandleGameMenuAction(EMaskyrGameMenuAction Action);
    // The packaged game signs in and reads its home from the server itself; no companion.
    bool bDirect=false;
    FString ServerHost=TEXT("127.0.0.1"),SessionToken;
    int32 ApiPort=8080;
    void LoadServer();
    void SetServer(const FString& Address);
    FString ServerUrl(int32 Port,const FString& Path) const;
    bool SendAccount(const FString& Command);
    bool CallAccount(const TCHAR* Verb,const TCHAR* Path,const FString& Body);
    void OnAccountResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void RefuseAccount(const FString& Code);
    void EndSession();
    // Playing with friends: a room on the game server, shared by its invite code.
    TSharedPtr<SMaskyrFriends> FriendsScreen;
    FHttpRequestPtr RoomRequest;
    EMaskyrRoomCall RoomAsked=EMaskyrRoomCall::None;
    TOptional<FMaskyrRoomState> Room;
    FString RoomTicket,SentRoomChoice,PlayedRoomMatch,RoomNotice;
    double NextRoom=0;
    bool bStartRoom=false,bRoomMatch=false;
    bool UpdateFriends(double Now);
    void RemoveFriendsScreen();
    void OpenRoom(const FString& Code);
    void LeaveRoom();
    void ForgetRoom();
    FString RoomChoice() const;
    bool CallRoom(EMaskyrRoomCall Asked,const TCHAR* Verb,const FString& Path,const FString& Body);
    void OnRoomResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void EnterMatch(const FString& Match,const FString& Key,const FString& ReceivedMode,bool bFriends);
    TSharedPtr<SMaskyrSignIn> SignInScreen;
    // A command from the start or home screen, sent once no other request is in flight.
    FString PendingMenuCommand;
    EMaskyrHomeTab CurrentTab=EMaskyrHomeTab::Play;
    bool bGuest=false,bRefreshProfile=false;
    void UpdateStartScreen();
    void RemoveStartScreen();
    void SubmitAccount(bool bRegister,const FString& Name,const FString& Password);
    FString AccountMessage() const;
    void ToggleLanguage();
    void HomeInput(APlayerController* PC);
    void OpenHomeTab(EMaskyrHomeTab Next);
    void ConfigureGameMenuPresentation(bool bEnabled);
    void EnterGameMenu();
    void RequestTraining();
    void OnTrainingResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void CancelTraining();
    FHttpRequestPtr TrainingResultRequest;
    FString ResultKey;
    int32 ResultAttempts=0;
    TOptional<FMaskyrTrainingResult> SoloResult;
    void RequestTrainingResult();
    void OnTrainingResult(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void ResetTrainingResult();
    FMaskyrPiazzaLife PiazzaLife;
    TOptional<FMaskyrVerticalObservation> VerticalLatest;
    TArray<TPair<double,FMaskyrVerticalObservation>> VerticalArriving;
    MaskyrPresentationMath::FramePacer VerticalPacer;
    TMap<int32,int32> LastStairSpeech;
    struct FVerticalLink {int32 Id=0;FVector Entry=FVector::ZeroVector;float Radius=.4f;bool bClimb=false,bDrop=false;FVector Exit=FVector::ZeroVector;FVector2D Outward=FVector2D::ZeroVector;bool bStairs=false,bDoor=false,bWalkway=false;TArray<FVector> JumpPath,StairPath,ClimbPath;};
    TArray<FVerticalLink> VerticalLinks;
    // The authored climb a traversing body is on, from its public position and the layout.
    bool FindClimb(const FVector& Feet,MaskyrPresentationMath::BodyMotion::RouteSample& Sample,FVector& Outward) const;
    struct FWindowVisual
    {
        int32 Id=0;
        FVector Origin=FVector::ZeroVector,Normal=FVector::ZeroVector;
        TWeakObjectPtr<USceneComponent> Leaf;
        float Opening=0;
        // Locked from outside in the evening; placed once the leaf has been put where it hangs.
        bool bNight=false,bPlaced=false;
    };
    TArray<FWindowVisual> WindowVisuals;
    int32 NearbyWindow=0;
    bool bNearbyWindowOpen=false,bNearbyWindowLocked=false,bWindowHang=false,bFacadeWindows=false;
    void UpdateWindowVisuals(float DeltaSeconds);
    UMaterialInterface* FixtureMaterial(const TCHAR* District,const TCHAR* Piazza,const FLinearColor& Plain,float Roughness,float Metallic);
    struct FPalaceDoorLeaf
    {
        FVector Hinge=FVector::ZeroVector;
        int32 Side=1;
        float Opening=0;
        bool bPlaced=false;
        TArray<TWeakObjectPtr<UStaticMeshComponent>> Pieces;
    };
    TArray<FPalaceDoorLeaf> PalaceDoors;
    // The match's own doors: the server says which are open, the view swings their leaves.
    struct FDoorVisual
    {
        MaskyrDoorMotion::Door Door;
        float Opening=0;
        bool bPlaced=false;
        TArray<TWeakObjectPtr<UStaticMeshComponent>> Pieces;
    };
    TArray<FDoorVisual> DoorVisuals;
    int32 NearbyDoor=0;
    bool bNearbyDoorOpen=false,bNearbyHatch=false,bNearbyDoorLocked=false,bNearGuard=false;
    int32 EveningTick=MAX_int32;
    bool ReadDoors(const TSharedPtr<FJsonObject>& Piazza);
    void BuildDoors();
    void UpdateDoors(float DeltaSeconds);
    void PlaceLid(const FDoorVisual& Visual,int32 Leaf);
    // Metres in layout axes.
    bool DoorInTheWay(const FVector& From,const FVector& To) const;
    void BuildPalaceDoors();
    void UpdatePalaceDoors(float DeltaSeconds);
    TArray<MaskyrPresentationMath::HandContact::Hold> ClimbHolds;
    TArray<MaskyrPresentationMath::BodyMotion::Ledge> Ledges;
    // Ticks between the last two frames: how far behind the latest one the bodies are drawn.
    int32 FrameGap=1;
    int32 LedgeHeldAt(const FVector& Feet,const FVector2D& Facing) const;
    // Stall posts declared by the layout; a still body on one is drawn as a merchant at work without any role flag on the wire.
    TArray<FVector2D> KeeperPosts;
    struct FActivitySpot
    {
        FVector Stand=FVector::ZeroVector;FVector2D Face=FVector2D::ZeroVector;MaskyrActivity::Kind Use=MaskyrActivity::Kind::None;
        // Beds only: the middle of the place to lie and the way the head goes.
        FVector2D Lie=FVector2D::ZeroVector,Head=FVector2D::ZeroVector;
    };
    TArray<FActivitySpot> ActivitySpots;
    // The places to sit among them (metres); seats side by side are one piece and share their talk.
    struct FSeat{FVector Stand=FVector::ZeroVector;FVector2D Face=FVector2D::ZeroVector;int32 Piece=0;uint32 Words=0;};
    TArray<FSeat> Seats;
    TArray<FActivitySpot> Beds;
    int32 SeatState=0;
    struct FChat
    {
        // The talk the player has joined, the subjects they moved on, and what they said. A piece of
        // furniture is named by its number; a knot in the street by -2 less one of its bodies.
        int32 Piece=-1,Changes=0,Choice=0,Subject=0;
        // How many others were in a knot and when, to ride over a glance away.
        int32 KnotSize=0;
        double ChosenAt=0,HeardAt=0;
        FString Line;
        bool bMine=false,bChoices=false;
    };
    FChat Chat;
    void BuildSeats();
    int32 SeatOf(const FMaskyrVerticalBody& Body) const;
    int32 BedOf(const FMaskyrVerticalBody& Body) const;
    TArray<const FMaskyrVerticalBody*> KnotNear(const FMaskyrVerticalBody& Own) const;
    void UpdateChat(const FMaskyrVerticalBody* Own,double Now,APlayerController* PC,bool bListening);
    int32 NearbyLink=0,NearbyClimbLink=0,NearbyDropLink=0,SocialCandidate=0;
    int32 EdgeHintState=0;
    bool bDropStrikeHint=false;
    FString VerticalAction=TEXT("none");
    int32 VerticalActionTarget=0,VerticalActionLink=0;
    struct FPulley{int32 Id=0;FVector Foot=FVector::ZeroVector;FVector2D Outward=FVector2D::ZeroVector;double Top=0,RiderHeight=-1,RiddenAt=-100;};
    TArray<FPulley> Pulleys; // metres
    int32 NearbyPulley=0;
    bool bPulleyReady=false;
    void RenderPulleys(double Now);
    // A mark holds a moment out of sight, with the camera on where it was last seen.
    double LockSeenAt=0;
    bool bLockInSight=false;
    FVector LockSeenPosition=FVector::ZeroVector;
    FMaskyrTargetNotice TargetNotice;
    bool LoadVerticalLayout();
    void OnVerticalMessage(const FString& Message);
    // Frames are decoded as they arrive and shown at the pace of their ticks.
    void ShowDueFrames(double Now);
    void ShowVerticalFrame(FMaskyrVerticalObservation&& Frame);
    void VerticalTick(float DeltaSeconds,double Now);
    FMaskyrViewControls Controls;
    FMaskyrCameraMotion CameraMotion;
    MaskyrPresentationMath::ShoulderRecovery CameraShoulder;
    FMaskyrCameraFollow CameraFollow;
    FMaskyrCameraShake CameraShake;
    TArray<FMaskyrGrabAssist::FAnchor> GrabAnchors;
    int32 GrabAnchorsFor=-1;
    int32 ReviewCombat=-1;
    FMaskyrScorePulse ScorePulse;
    FMaskyrIncomingCue IncomingCue;
    FMaskyrDustField Dust;
    FMaskyrClientOptions Options;
    bool bOptionsOpen=false;
    FString ReviewCaptureFile;
    double ReviewCaptureStarted=0;
    bool bReviewCaptureRequested=false;
    bool ReviewCaptureTick(double Now);
    bool bReviewTraining=false,bReviewHome=false,bReviewTrainingStarted=false,bReviewOriginReady=false;
    int32 OverviewPose=-1;
    FVector ReviewOrigin=FVector::ZeroVector;
    FString ReviewEvidence;
    void ReviewTrainingTick(double Now);
    void LoadClientOptions();
    void LoadTrainingPreferences();
    void SaveTrainingPreferences();
    void ApplyClientOptions(bool bSave);
    FVector PreviousCameraOrigin=FVector::ZeroVector;
    bool bCameraOriginReady=false;
    double FrameMs=0,PresentationMs=0,FeedbackUntil=0;
    TArray<FMaskyrFeedbackEvent> Feedback;
    double LastReceive=0,NextInput=0,ConnectedAt=0;
    int32 HighestSent=0,PendingAbility=0,LockedId=0;
    bool bStrikeHint=false;
    void UpdateTargetLock(bool bToggle);
    bool PublicLine(const FMaskyrPublicBody& Own,const FMaskyrPublicBody& Candidate) const;
    bool bPendingStrike=false,bFailed=false,bConnected=false,bTerminal=false;
    void MenuTick(double Now);
    bool SendMenu(const FString& Command);
    void OnMenuResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    void CancelMenu();
    void CloseSocket();
    void TransportLost();
    void ReturnToMenu();
    void ResetMatchState();
    void RestartTraining();
    void PollReady();
    void OnReadyResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess);
    bool ConnectMatch(const FString& Match,const FString& InTicket);
    void CancelReady();
    void OnConnected();
    void OnMessage(const FString& Message);
    void OnError(const FString& Error);
    void OnClosed(int32 Code,const FString& Reason,bool bClean);
    void Fail();
    bool Apply(const FMaskyrPracticeObservation& Frame);
    bool BuildMap(const FString& Map);
    bool RenderBodies(float DeltaSeconds,double Now);
    void Freeze();
    void Clear();
};

UCLASS()
class MASKYR_API AMaskyrPracticeGameMode:public AGameModeBase
{
    GENERATED_BODY()
public:
    AMaskyrPracticeGameMode();
    virtual void StartPlay() override;
};
