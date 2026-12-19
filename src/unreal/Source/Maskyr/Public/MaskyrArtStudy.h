#pragma once
#include "CoreMinimal.h"

// Presentation geometry, independent of engine actors, input, and hidden roles.
// Coordinates: Unreal centimetres, +X forward, +Z up.
enum class EMaskyrStudyShape:uint8 {Box,Sphere,Cylinder};
enum class EMaskyrStudyTone:uint8
{
    Noble,Alchemist,Mercenary,Phantom,Skin,Leather,Linen,Metal,Stone,Plaster,Wood,Water,Paving,Cloth,Smoke,Merchant,Scholar,Artisan,Pilgrim,Dust,BirdFeather,BirdWing,BirdNeck,BirdFoot,FountainSpray,Count
};
struct FMaskyrStudyPart
{
    EMaskyrStudyShape Shape=EMaskyrStudyShape::Box;
    EMaskyrStudyTone Tone=EMaskyrStudyTone::Stone;
    FTransform Transform=FTransform::Identity;
};
struct FMaskyrStudyObstacle {FVector Center,Size;};
struct FMaskyrGaitPose
{
    double Leg=0,Arm=0,Knee=0,Elbow=0,Bob=0,HeadYaw=0,BodyRoll=0,Breath=0;
    double GestureArm=0,GestureElbow=0;
    int32 GestureSide=1;
};
struct FMaskyrGait
{
    double Phase=0;
    float Speed=0;
    void Reset(int32 Id);
    void Advance(float Target,double Seconds);
    FMaskyrGaitPose Sample(int32 Id,float AtSpeed,double Seconds) const;
};
class FMaskyrArtStudy
{
public:
    static bool Detailed(double DistanceCm,bool bWasDetailed);
    static FLinearColor Color(EMaskyrStudyTone Tone);
    static float Roughness(EMaskyrStudyTone Tone);
    static void Avatar(int32 Appearance,const FMaskyrGaitPose& Pose,bool bDetailed,TArray<FMaskyrStudyPart>& Out);
    static const TArray<FMaskyrStudyObstacle>& Obstacles();
    static void Courtyard(bool bCourtyard,TArray<FMaskyrStudyPart>& Out);
};

struct FMaskyrDustPulse {FVector Foot=FVector::ZeroVector;double Started=0;uint32 Seed=0;};
struct FMaskyrDustField
{
    TArray<FMaskyrDustPulse> Pulses;
    void Reset(){Pulses.Reset();}
    void Prune(double Now)
    {Pulses.RemoveAll([Now](const FMaskyrDustPulse& P){return Now<P.Started||Now-P.Started>=.65;});}
    void Add(const FVector& Foot,double Now,float Speed,int32 Id)
    {
        if(Id<=0||Foot.ContainsNaN()||!FMath::IsFinite(Now)||!FMath::IsFinite(Speed)||Speed<3.5f)return;
        Prune(Now);
        if(Pulses.Num()>=24)Pulses.RemoveAt(0);
        Pulses.Add({Foot,Now,static_cast<uint32>(Id)*2654435761u});
    }
    TArray<FTransform> Sample(double Now,const FVector& Listener) const
    {
        TArray<FTransform> Result;
        if(!FMath::IsFinite(Now)||Listener.ContainsNaN())return Result;
        for(const auto& P:Pulses)
        {
            const double Age=(Now-P.Started)/.65;
            if(Age<0||Age>=1||FVector::DistSquared(P.Foot,Listener)>1200.*1200.)continue;
            const double Angle=(P.Seed%997u)*2.*PI/997.;
            const FVector Offset(FMath::Cos(Angle)*Age*14.,FMath::Sin(Angle)*Age*14.,5.+Age*12.);
            const double Size=(.055+.065*Age)*FMath::Max(.03,1.-Age*Age);
            Result.Add(FTransform(FRotator::ZeroRotator,P.Foot+Offset,FVector(Size,Size,Size*.65)));
        }
        return Result;
    }
};
