#pragma once
#include "CoreMinimal.h"
#include "MaskyrArtStudy.h"

// Presentation of loose world objects (crates, barrels, jugs, baskets) and their shattering. Cosmetic only: the server owns
// every state. Inputs are public positions in metres; outputs are Unreal centimetres.
enum class EMaskyrMovableKind:uint8 {Crate,Barrel,Jug,Basket,Count};

struct FMaskyrMovableModel
{
    static bool KindFromName(const FString& Name,EMaskyrMovableKind& Out)
    {
        if(Name==TEXT("crate")){Out=EMaskyrMovableKind::Crate;return true;}
        if(Name==TEXT("barrel")){Out=EMaskyrMovableKind::Barrel;return true;}
        if(Name==TEXT("jug")){Out=EMaskyrMovableKind::Jug;return true;}
        if(Name==TEXT("basket")){Out=EMaskyrMovableKind::Basket;return true;}
        return false;
    }
    // Height in centimetres, used to centre carried objects on the carrier's hands.
    static float HeightCm(EMaskyrMovableKind Kind)
    {
        switch(Kind){case EMaskyrMovableKind::Crate:return 70.f;case EMaskyrMovableKind::Barrel:return 90.f;case EMaskyrMovableKind::Jug:return 34.f;default:return 36.f;}
    }
    // Half the width in metres, where the hands of whoever carries it go.
    static double HalfWide(EMaskyrMovableKind Kind)
    {
        switch(Kind){case EMaskyrMovableKind::Crate:return .35;case EMaskyrMovableKind::Barrel:return .29;case EMaskyrMovableKind::Jug:return .17;default:return .25;}
    }
    static void Piece(TArray<FMaskyrStudyPart>& Out,EMaskyrStudyShape Shape,EMaskyrStudyTone Tone,const FVector& Local,const FVector& SizeCm,const FQuat& Rotation,const FTransform& World)
    {
        FMaskyrStudyPart P;P.Shape=Shape;P.Tone=Tone;
        // The engine primitives are 100 cm wide, so scale is size / 100.
        P.Transform=FTransform(FQuat::Identity,Local,SizeCm/100.f)*FTransform(Rotation)*World;
        Out.Add(P);
    }
    // Model standing on the ground at World's location (base centre), rotated by its yaw.
    static void Build(EMaskyrMovableKind Kind,const FTransform& World,TArray<FMaskyrStudyPart>& Out)
    {
        using S=EMaskyrStudyShape;using T=EMaskyrStudyTone;const FQuat Id=FQuat::Identity;
        switch(Kind)
        {
        case EMaskyrMovableKind::Crate:
            Piece(Out,S::Box,T::Wood,FVector(0,0,35),FVector(66,66,66),Id,World);
            for(int32 I=0;I<4;++I)
            {
                const double A=I*PI/2;
                Piece(Out,S::Box,T::Leather,FVector(FMath::Cos(A)*33,FMath::Sin(A)*33,35),FVector(I%2?70:5,I%2?5:70,70),Id,World);
            }
            Piece(Out,S::Box,T::Leather,FVector(0,0,67),FVector(70,70,5),Id,World);
            break;
        case EMaskyrMovableKind::Barrel:
            Piece(Out,S::Cylinder,T::Wood,FVector(0,0,45),FVector(54,54,86),Id,World);
            Piece(Out,S::Cylinder,T::Metal,FVector(0,0,20),FVector(57,57,5),Id,World);
            Piece(Out,S::Cylinder,T::Metal,FVector(0,0,70),FVector(57,57,5),Id,World);
            Piece(Out,S::Cylinder,T::Leather,FVector(0,0,88),FVector(46,46,3),Id,World);
            break;
        case EMaskyrMovableKind::Jug:
            Piece(Out,S::Sphere,T::Merchant,FVector(0,0,15),FVector(30,30,30),Id,World);
            Piece(Out,S::Cylinder,T::Merchant,FVector(0,0,30),FVector(11,11,10),Id,World);
            Piece(Out,S::Cylinder,T::Merchant,FVector(0,0,35),FVector(15,15,3),Id,World);
            Piece(Out,S::Box,T::Merchant,FVector(11,0,22),FVector(3,4,14),Id,World);
            break;
        default:
            Piece(Out,S::Cylinder,T::Linen,FVector(0,0,15),FVector(46,46,30),Id,World);
            Piece(Out,S::Cylinder,T::Wood,FVector(0,0,31),FVector(50,50,4),Id,World);
            Piece(Out,S::Sphere,T::Alchemist,FVector(8,4,32),FVector(18,18,14),Id,World);
            Piece(Out,S::Sphere,T::Mercenary,FVector(-8,-3,31),FVector(16,16,12),Id,World);
            break;
        }
    }
    // Spin of a thrown object: it tumbles faster the longer it has flown, then stops when it lands.
    static FQuat Tumble(double AgeSeconds,int32 Id)
    {
        if(!FMath::IsFinite(AgeSeconds)||AgeSeconds<0)return FQuat::Identity;
        const double Axis=(Id%7)*.9;
        return FQuat(FVector(FMath::Cos(Axis),FMath::Sin(Axis),.3).GetSafeNormal(),FMath::Fmod(AgeSeconds*9.,2.*PI));
    }
    // Shards thrown outwards, falling and fading in size; zero after the burst, always within twelve pieces.
    static constexpr int32 DebrisPieces=12;
    static constexpr double DebrisSeconds=.8;
    static int32 Debris(EMaskyrMovableKind Kind,double AgeSeconds,const FVector& Where,int32 Id,TArray<FMaskyrStudyPart>& Out)
    {
        if(!FMath::IsFinite(AgeSeconds)||AgeSeconds<0||AgeSeconds>=DebrisSeconds||Where.ContainsNaN())return 0;
        const double Fade=1.-AgeSeconds/DebrisSeconds;
        const EMaskyrStudyTone Tone=Kind==EMaskyrMovableKind::Jug?EMaskyrStudyTone::Merchant:Kind==EMaskyrMovableKind::Barrel?EMaskyrStudyTone::Wood:
            Kind==EMaskyrMovableKind::Basket?EMaskyrStudyTone::Linen:EMaskyrStudyTone::Wood;
        for(int32 I=0;I<DebrisPieces;++I)
        {
            const double A=I*(2.*PI/DebrisPieces)+Id*.7+I*.5,Speed=70.+((I*37)%50);
            const double R=Speed*AgeSeconds,Rise=140.*AgeSeconds-480.*AgeSeconds*AgeSeconds;
            FMaskyrStudyPart P;P.Shape=EMaskyrStudyShape::Box;P.Tone=Tone;
            const double Size=(.035+.02*((I*13)%5)/4.)*FMath::Max(.15,Fade);
            P.Transform=FTransform(FRotator(AgeSeconds*420.+I*30,AgeSeconds*310.,AgeSeconds*250.),
                Where+FVector(FMath::Cos(A)*R,FMath::Sin(A)*R,FMath::Max(2.,HeightCm(Kind)*.5+Rise)),FVector(Size,Size*1.6,Size*.6));
            Out.Add(P);
        }
        return DebrisPieces;
    }
};
