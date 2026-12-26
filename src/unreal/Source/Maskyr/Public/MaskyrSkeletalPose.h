#pragma once
#include "CoreMinimal.h"
#include "MaskyrBodyMotion.h"
#include "MaskyrVerticalWire.h"

enum class EMaskyrSkeletalClip:uint8 {Idle,Walk,Run,Strike,Hit,Down,Respawn,Parry,Climb,Jump,Stun,TalkIdle,TalkWalk,JumpStart,Land,Work,Browse,Kneel,Drink,Roll,Sit,SitTalk,Stagger,SitDown,StandUp,Lie,Hang,Mantle,Leap,Fall,LandDeep,DownForward,WallClimb,Count};

// Cosmetic jump timing. It consumes observed motion and never changes the
// authoritative position or locomotion phase.
struct FMaskyrAirSample
{
    EMaskyrSkeletalClip Clip=EMaskyrSkeletalClip::Idle;
    float LandingWeight=0.f,LandingPhase=0.f,JumpPhase=-1.f;
};
struct FMaskyrAirMotion
{
    static constexpr double RollSeconds=.62,DeepSeconds=.8;
    bool bSawGround=false,bAir=false,bTakeoff=false,bLanding=false,bLeap=false,bRolling=false,bDeep=false;
    double AirStart=0.,LandStart=0.,LastTime=-1.,Peak=0.;
    float LandStrength=0.f,LandDuration=0.f,GroundSpeed=0.f;
    void Reset(){*this=FMaskyrAirMotion();}
    // Height is the feet in metres; it only measures how far the body dropped. bMoves says the pack has
    // the leap, the long fall and the landing on one knee.
    FMaskyrAirSample Update(const FString& Motion,EMaskyrSkeletalClip Base,float Speed,double Now,bool bEnabled,double Height=0.,bool bMoves=false)
    {
        using C=EMaskyrSkeletalClip;
        FMaskyrAirSample Result;Result.Clip=Base;
        if(!bEnabled||!FMath::IsFinite(Now)||Now<0){Reset();return Result;}
        if(LastTime>=0&&Now<LastTime)Reset();
        LastTime=Now;
        if(!FMath::IsFinite(Height))Height=0.;
        // A drop attack takes off like any jump.
        const bool Jumped=Motion==TEXT("airborne")||Motion==TEXT("plunge");
        const bool Airborne=Jumped||Motion==TEXT("interrupted")||Motion==TEXT("descending");
        if(Airborne)
        {
            if(!bAir)
            {
                AirStart=Now;Peak=Height;bTakeoff=bSawGround&&Jumped;
                bLeap=bTakeoff&&Motion==TEXT("airborne")&&MaskyrPresentationMath::BodyMotion::RunningTakeoff(GroundSpeed);
            }
            Peak=FMath::Max(Peak,Height);
            bAir=true;bSawGround=false;bLanding=bRolling=bDeep=false;
            const float Age=static_cast<float>(FMath::Max(0.,Now-AirStart));
            // A running jump holds one long stride before gathering the legs.
            if(bLeap&&Motion==TEXT("airborne")&&Age<.42f)
            {
                Result.Clip=bMoves?C::Leap:C::Run;Result.JumpPhase=bMoves?.15f+.6f*Age/.42f:.42f;
            }
            // The push-off and tuck carry the rise of the .89 s managed jump arc.
            else if(bTakeoff&&Jumped&&Age<.40f)Result.Clip=C::JumpStart;
            // Longer or deeper than any jump, the body falls with its arms out. A dive keeps the blade ready.
            else if(bMoves&&Motion!=TEXT("plunge")&&(Age>1.1f||Peak-Height>2.5))Result.Clip=C::Fall;
            else if(Result.Clip==C::Jump)
            {
                // Then scrub the airborne loop on the way down, so it never freezes.
                const float T=FMath::Clamp((Age-.40f)/.49f,0.f,1.f);
                Result.JumpPhase=bTakeoff?.18f+.75f*T:.25f+.5f*T;
            }
            return Result;
        }
        if(Motion!=TEXT("grounded"))
        {
            bAir=bTakeoff=bLanding=bSawGround=bLeap=bRolling=bDeep=false;
            return Result;
        }
        const float SafeSpeed=FMath::IsFinite(Speed)?FMath::Clamp(Speed,0.f,5.f):0.f;
        if(bAir)
        {
            using MaskyrPresentationMath::BodyMotion::Landing;
            const Landing Kind=MaskyrPresentationMath::BodyMotion::LandingFor(Peak-Height,SafeSpeed);
            LandStrength=Kind==Landing::Heavy?1.15f:FMath::Clamp(static_cast<float>((Now-AirStart)/.35),.45f,1.f);
            LandDuration=Kind==Landing::Heavy?.6f:.22f+.16f*LandStrength;
            LandStart=Now;bRolling=Kind==Landing::Roll;bDeep=bMoves&&Kind==Landing::Heavy;
            bLanding=!bRolling&&!bDeep;bAir=bTakeoff=bLeap=false;
        }
        bSawGround=true;GroundSpeed=SafeSpeed;
        const bool Locomotion=Base==C::Idle||Base==C::Walk||Base==C::Run||Base==C::TalkIdle||Base==C::TalkWalk;
        if(!Locomotion){bLanding=bRolling=bDeep=false;return Result;}
        if(bDeep)
        {
            // Down on one knee, held a moment; moving off ends it at once.
            const float T=static_cast<float>((Now-LandStart)/DeepSeconds);
            if(T<1.f&&SafeSpeed<1.2f){Result.Clip=C::LandDeep;Result.JumpPhase=FMath::Clamp(T*1.25f,0.f,.999f);return Result;}
            bDeep=false;
        }
        if(bRolling)
        {
            const float T=static_cast<float>((Now-LandStart)/RollSeconds);
            if(T<1.f){Result.Clip=C::Roll;Result.JumpPhase=.2f+.65f*FMath::Max(0.f,T);return Result;}
            bRolling=false;
        }
        if(bLanding)
        {
            const float Phase=FMath::Clamp(static_cast<float>((Now-LandStart)/LandDuration),0.f,1.f);
            if(Phase>=1.f){bLanding=false;return Result;}
            // Full weight while the knees give way, then ease out as the body rises.
            const float Fade=FMath::Clamp((Phase-.3f)/.7f,0.f,1.f);
            const float Ease=Fade*Fade*(3.f-2.f*Fade);
            Result.LandingWeight=FMath::Min(1.f,LandStrength*(.85f-.07f*SafeSpeed))*(1.f-Ease);
            // The leap's landing starts as the feet arrive; the older one a touch earlier in its clip.
            Result.LandingPhase=bMoves?.7f*Phase:.05f+.65f*Phase;
        }
        return Result;
    }
};

// The public windup telegraph lasts nine authoritative ticks (30 Hz).
// The authored strike peaks at .66 normalized time. Recovery is cosmetic only;
// it cannot imply that the strike hit, killed or targeted a particular role.
struct FMaskyrStrikePhase
{
    static constexpr int32 WindupTicks=9,RecoveryTicks=6,PlungeStrikeTicks=4;
    static constexpr float Extension=.66f;
    int32 Start=-1,End=-1;
    void Reset(){Start=End=-1;}
    // A drop attack resolves a few ticks after landing, so its swing starts part way through.
    void Land(int32 Tick){Start=Tick-(WindupTicks-PlungeStrikeTicks);End=-1;}
    void Observe(int32 Tick,bool bWindup,bool bEligible)
    {
        if(!bEligible||Tick<0){Reset();return;}
        if(bWindup)
        {
            if(Start<0||End>=0){Start=Tick;End=-1;}
            return;
        }
        if(Start<0)return;
        if(End<0)
        {
            const int32 Observed=Tick-Start;
            if(Observed<WindupTicks-1||Observed>WindupTicks+1){Reset();return;}
            End=Tick;
        }
        if(Tick-End>=RecoveryTicks)Reset();
    }
    float Sample(double Tick)const
    {
        if(Start<0||!FMath::IsFinite(Tick)||Tick<Start)return -1.f;
        if(End<0)return Extension*static_cast<float>(FMath::Clamp((Tick-Start)/WindupTicks,0.,1.));
        if(Tick<End||Tick>=End+RecoveryTicks)return -1.f;
        return Extension+(1-Extension)*static_cast<float>((Tick-End)/RecoveryTicks);
    }
};

// No player/NPC classification, own-only state or hidden role enters this selector.
class FMaskyrSkeletalPose
{
public:
    // bMoves says the pack has the clips made for hanging, clambering and climbing (#358).
    static EMaskyrSkeletalClip Select(const FString& Motion,float Speed,bool bWindup,bool bStaggered,bool bConversing=false,bool bMoves=false)
    {
        using C=EMaskyrSkeletalClip;
        if(bStaggered)return C::Stun;
        if(bWindup)return C::Strike;
        // Letting go of a ledge is a fall, not a climb.
        if(Motion==TEXT("descending"))return C::Jump;
        if(Motion==TEXT("mantle"))return bMoves?C::Mantle:C::Climb;
        // "hanging" is the server's, seen only if no exported edge matches the body.
        if(Motion==TEXT("hanging"))return bMoves?C::Hang:C::Climb;
        if(Motion==TEXT("traversing"))return C::Climb;
        // On an edge or a wall the limbs are placed one by one over the pose, a still body without a better one.
        if(Motion==TEXT("hang"))return bMoves?C::Hang:C::Idle;
        if(Motion==TEXT("wall"))return bMoves?C::WallClimb:C::Idle;
        if(Motion==TEXT("airborne")||Motion==TEXT("interrupted")||Motion==TEXT("plunge"))return C::Jump;
        if(bConversing&&Speed<1.8f)return Speed>=.18f?C::TalkWalk:C::TalkIdle;
        return Speed>=3.5f?C::Run:Speed>=.08f?C::Walk:C::Idle;
    }
    static bool Loops(EMaskyrSkeletalClip Clip)
    {
        using C=EMaskyrSkeletalClip;
        return Clip==C::Idle||Clip==C::Walk||Clip==C::Run||Clip==C::Climb||Clip==C::TalkIdle||Clip==C::TalkWalk||
            Clip==C::Sit||Clip==C::SitTalk||Clip==C::Hang||Clip==C::Fall||Clip==C::WallClimb;
    }
    static bool PreservePhase(EMaskyrSkeletalClip From,EMaskyrSkeletalClip To)
    {
        using C=EMaskyrSkeletalClip;
        auto Locomotion=[](C Clip){return Clip==C::Walk||Clip==C::TalkWalk||Clip==C::Run;};
        return Locomotion(From)&&Locomotion(To);
    }
    static float InitialPhase(int32 Id)
    {return (static_cast<uint32>(Id)*2654435761u%997u)/997.f;}
    // Match the Renaissance walk cycle and scale climbing to the observed path speed.
    static float Rate(EMaskyrSkeletalClip Clip,float Speed,bool bRenaissance=false)
    {
        using C=EMaskyrSkeletalClip;
        if(!FMath::IsFinite(Speed))return 1;
        if(bRenaissance&&Clip==C::Climb)return .85f*FMath::Clamp(Speed/1.8f,.3f,1.25f);
        if(bRenaissance&&Clip==C::JumpStart)return 1.5f;
        if(bRenaissance&&Clip==C::Land)return 2.1f;
        const float WalkReference=bRenaissance?1.4f:2.2f;
        return (Clip==C::Walk||Clip==C::TalkWalk)?FMath::Clamp(Speed/WalkReference,.5f,1.7f):
            Clip==C::Run?FMath::Clamp(Speed/5.f,.5f,1.6f):1.f;
    }
    // Cross-fade length in seconds; combat reacts fast, gait changes ease.
    static float BlendSeconds(EMaskyrSkeletalClip From,EMaskyrSkeletalClip To)
    {
        using C=EMaskyrSkeletalClip;
        // The stumble gives way to the fall, and a figure flat on its back starts to rise.
        if(From==C::Stagger&&To==C::Stun)return .18f;
        if(To==C::Hit||To==C::Stun||To==C::Stagger)return .05f;
        if(To==C::Strike||To==C::Parry)return .08f;
        if(To==C::Down||To==C::DownForward)return .15f;
        if(To==C::Roll)return .1f;
        if(To==C::LandDeep)return .06f;
        if(From==C::LandDeep)return .3f;
        // The arms come up into a long fall; a hand finds a hold quickly and rises slowly off it.
        if(To==C::Fall)return .3f;
        if(To==C::Hang||To==C::Mantle||To==C::Leap)return .12f;
        if(From==C::Mantle)return .25f;
        if(From==C::Roll)return .18f;
        if(From==C::Lie||To==C::Lie)return .6f;
        // These carry the body onto the seat and off it themselves.
        if(From==C::SitDown||To==C::SitDown||From==C::StandUp||To==C::StandUp)return .22f;
        // Sitting down and getting up take their time; starting to talk on the seat less.
        const auto Seated=[](C Each){return Each==C::Sit||Each==C::SitTalk;};
        if(Seated(From)!=Seated(To))return .45f;
        if(Seated(From))return .35f;
        // Getting down to the floor and up again takes longer than changing gait.
        if(From==C::Kneel||To==C::Kneel)return .45f;
        if(From==C::JumpStart&&To==C::Jump)return .22f;
        if(To==C::Jump||To==C::JumpStart||To==C::Climb||To==C::WallClimb)return .1f;
        if(From==C::Hang||From==C::Leap||From==C::Fall)return .2f;
        if(To==C::Land)return .06f;
        if(From==C::Strike||From==C::Parry||From==C::Jump||From==C::Climb||From==C::Down)return .2f;
        return .22f;
    }
    // Match the authored extension to the observed windup with continuous
    // velocity across the transition into recovery.
    static float StrikeWarp(float Phase)
    {
        constexpr float Server=FMaskyrStrikePhase::Extension,Clip=.35f;
        if(!FMath::IsFinite(Phase)||Phase<=0.f)return 0.f;
        if(Phase>=1.f)return 1.f;
        constexpr float A=Clip/Server,B=(1.f-Clip)/(1.f-Server);
        constexpr float Join=2.f*A*B/(A+B);
        const auto Hermite=[](float T,float Y0,float Y1,float M0,float M1)
        {
            const float T2=T*T,T3=T2*T;
            return (2*T3-3*T2+1)*Y0+(T3-2*T2+T)*M0+(-2*T3+3*T2)*Y1+(T3-T2)*M1;
        };
        return Phase<=Server?Hermite(Phase/Server,0,Clip,A*Server*.5f,Join*Server):
            Hermite((Phase-Server)/(1.f-Server),Clip,1,Join*(1.f-Server),B*(1.f-Server)*.5f);
    }
    static float MovementSpeed(const FVector& From,const FVector& To,float DeltaSeconds)
    {
        if(From.ContainsNaN()||To.ContainsNaN()||!FMath::IsFinite(DeltaSeconds)||DeltaSeconds<=0)return 0;
        return static_cast<float>(FMath::Clamp(FVector::Dist2D(From,To)/(100.0*DeltaSeconds),0.0,5.0));
    }
    // Turn the visible body toward the wall using elapsed time, preserving
    // consistent response across render rates.
    static FQuat FaceWall(const FQuat& Current,const FVector2D& Outward,float DeltaSeconds)
    {
        if(Current.ContainsNaN()||Outward.ContainsNaN()||Outward.IsNearlyZero()||
           !FMath::IsFinite(DeltaSeconds)||DeltaSeconds<=0.f)return Current;
        const float Alpha=1.f-FMath::Exp(-14.f*FMath::Clamp(DeltaSeconds,0.f,.1f));
        return FQuat::Slerp(Current,FacingRotation(-Outward),Alpha).GetNormalized();
    }
    static FQuat FacingRotation(const FVector2D& Facing)
    {
        if(Facing.ContainsNaN()||Facing.SizeSquared()<.000001)return FQuat::Identity;
        constexpr double AssetYawOffset=-90;
        return FRotator(0,FMath::RadiansToDegrees(FMath::Atan2(Facing.Y,Facing.X))+AssetYawOffset,0).Quaternion();
    }
    static uint8 ClipIndex(EMaskyrSkeletalClip Clip)
    {return static_cast<uint8>(Clip);}
};

 
// Keep the rendered wall turn independent of snapshot-facing interpolation.
struct FMaskyrWallFacing
{
    FQuat Rotation=FQuat::Identity;
    bool bActive=false;
    void Reset(){bActive=false;Rotation=FQuat::Identity;}
    FQuat Update(const FQuat& Initial,const FVector2D& Outward,float DeltaSeconds)
    {
        if(Initial.ContainsNaN()||Outward.ContainsNaN()||Outward.IsNearlyZero())
        {Reset();return Initial;}
        if(!bActive){Rotation=Initial;bActive=true;}
        Rotation=FMaskyrSkeletalPose::FaceWall(Rotation,Outward,DeltaSeconds);
        return Rotation;
    }
};

// Infer plausible conversations from the same public pose of every figure.
// A pair can be unrelated; this is deliberately not authoritative membership.
class FMaskyrSocialPresentation
{
public:
    static bool Eligible(const FMaskyrVerticalBody& B)
    {
        return B.Id>0&&B.bVisible&&!B.bWindup&&!B.bStaggered&&B.Motion==TEXT("grounded")&&
            !B.Position.ContainsNaN()&&!B.Facing.ContainsNaN()&&FMath::IsFinite(B.Speed)&&B.Speed>=0&&B.Speed<=2.35f;
    }
    static bool Pair(const FMaskyrVerticalBody& A,const FMaskyrVerticalBody& B)
    {
        if(A.Id==B.Id||!Eligible(A)||!Eligible(B)||FMath::Abs(A.Position.Z-B.Position.Z)>.2)return false;
        const FVector2D Delta(B.Position.X-A.Position.X,B.Position.Y-A.Position.Y);
        const double D=Delta.Size();if(D<.6||D>2.6)return false;
        const FVector2D N=Delta/D,AF=A.Facing.GetSafeNormal(),BF=B.Facing.GetSafeNormal();
        if(AF.IsNearlyZero()||BF.IsNearlyZero())return false;
        if(A.Speed<=.18f&&B.Speed<=.18f)
            return FVector2D::DotProduct(AF,N)>=.35&&FVector2D::DotProduct(BF,-N)>=.35;
        return A.Speed>=.15f&&B.Speed>=.15f&&FMath::Abs(A.Speed-B.Speed)<=.35f&&
            FVector2D::DotProduct(AF,BF)>=.7&&FMath::Abs(FVector2D::DotProduct(AF,N))<=.7&&
            FMath::Abs(FVector2D::DotProduct(BF,N))<=.7;
    }
};

// Public poses alone identify a raised speaker and the people facing them.
// Every figure is evaluated by the same rules.
class FMaskyrAudiencePresentation
{
public:
    static bool Listens(const FMaskyrVerticalBody& Listener,const FMaskyrVerticalBody& Speaker)
    {
        if(Listener.Id==Speaker.Id||!FMaskyrSocialPresentation::Eligible(Listener)||
           !FMaskyrSocialPresentation::Eligible(Speaker))return false;
        const double Height=Speaker.Position.Z-Listener.Position.Z;
        const FVector2D Delta(Speaker.Position.X-Listener.Position.X,Speaker.Position.Y-Listener.Position.Y);
        const double Distance=Delta.Size();
        if(Height<.65||Height>1.6||Distance<1.5||Distance>5.5)return false;
        return FVector2D::DotProduct(Listener.Facing.GetSafeNormal(),Delta/Distance)>=.6&&
            FVector2D::DotProduct(Speaker.Facing.GetSafeNormal(),-Delta/Distance)>=.35;
    }
    static bool Speaker(const FMaskyrVerticalBody& Candidate,TArrayView<const FMaskyrVerticalBody> Bodies)
    {
        int32 Count=0;
        for(const auto& Body:Bodies)if(Listens(Body,Candidate)&&++Count>=2)return true;
        return false;
    }
};
