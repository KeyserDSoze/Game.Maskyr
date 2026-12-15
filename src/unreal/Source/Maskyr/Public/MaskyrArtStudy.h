#pragma once
#include "CoreMinimal.h"

// Presentation geometry, independent of engine actors, input, and hidden roles.
// Coordinates: Unreal centimetres, +X forward, +Z up.
enum class EMaskyrStudyShape:uint8 {Box,Sphere,Cylinder};
enum class EMaskyrStudyTone:uint8
{
    Noble,Alchemist,Mercenary,Phantom,Skin,Leather,Linen,Metal,Stone,Plaster,Wood,Water,Paving,Cloth,Smoke,Merchant,Scholar,Artisan,Pilgrim,Count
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
