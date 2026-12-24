#include "MaskyrArtStudy.h"
#include "MaskyrLooks.h"

namespace
{
    using S=EMaskyrStudyShape;
    using T=EMaskyrStudyTone;
    void Part(TArray<FMaskyrStudyPart>& Out,S Shape,T Tone,const FVector& Center,const FVector& Size,
        const FRotator& Rotation=FRotator::ZeroRotator)
    {
        Out.Add({Shape,Tone,FTransform(Rotation,Center,Size/100.0)});
    }
    void Limb(TArray<FMaskyrStudyPart>& Out,const FVector& Joint,double Length,double Width,double Pitch,T Tone,
        S Shape=S::Box)
    {
        const FRotator R(Pitch,0,0);
        Part(Out,Shape,Tone,Joint+R.RotateVector(FVector(0,0,-Length*.5)),FVector(Width,Width,Length),R);
    }
    FVector End(const FVector& Joint,double Length,double Pitch)
    {return Joint+FRotator(Pitch,0,0).RotateVector(FVector(0,0,-Length));}
}

void FMaskyrGait::Reset(int32 Id){Phase=0;Speed=0;}
void FMaskyrGait::Advance(float Target,double Dt)
{
    if(!FMath::IsFinite(Target)||!FMath::IsFinite(Dt)||Dt<0)return;
    const double V=FMath::Clamp(static_cast<double>(Target),0.0,5.0);
    // Exact integral of exponentially filtered speed: independent of render step size.
    const double Decay=FMath::Exp(-12.0*Dt);
    const double Distance=V*Dt+(static_cast<double>(Speed)-V)*(1.0-Decay)/12.0;
    Phase=FMath::Fmod(Phase+FMath::Max(0.0,Distance)/1.6,1.0);
    Speed=static_cast<float>(V+(Speed-V)*Decay);
}
FMaskyrGaitPose FMaskyrGait::Sample(int32 Id,float AtSpeed,double Time) const
{
    const double V=FMath::Clamp(static_cast<double>(AtSpeed),0.0,5.0);
    const double Strength=V/5.0,Wave=FMath::Sin(2.0*PI*Phase);
    const uint32 Seed=static_cast<uint32>(Id)*2654435761u+2246822519u;
    const double Offset=(Seed&65535u)*(2.0*PI/65536.0);
    const double Tm=FMath::Fmod(FMath::Max(0.0,Time),3600.0);
    const double Idle=FMath::Clamp(1-V/1.5,0.0,1.0);
    const double Weight=Idle*Idle*(3-2*Idle);
    FMaskyrGaitPose P;
    P.Leg=Wave*45*Strength;P.Arm=-P.Leg*.65;P.Knee=42*Strength;P.Elbow=25*Strength;
    P.Bob=FMath::Abs(Wave)*3.5*Strength;
    P.HeadYaw=18*Weight*FMath::Sin(Tm*.55+Offset);
    P.BodyRoll=2.5*Weight*FMath::Sin(Tm*.61+Offset);
    P.Breath=.8*(1-Strength)*FMath::Sin(Tm*2.15+Offset);
    return P;
}
bool FMaskyrArtStudy::Detailed(double Distance,bool Was)
{return Distance<=(Was?1400.0:1100.0);}
FLinearColor FMaskyrArtStudy::Color(T Tone)
{
    static const FColor Colors[]={
        FColor(126,44,40),FColor(46,111,85),FColor(153,113,48),FColor(49,62,93),
        FColor(179,136,104),FColor(70,43,29),FColor(204,187,154),FColor(128,133,132),
        FColor(158,144,122),FColor(202,177,142),FColor(104,72,47),FColor(64,132,142),
        FColor(126,117,105),FColor(137,66,50),FColor(176,174,166),FColor(151,87,42),FColor(93,56,126),FColor(36,117,132),FColor(160,146,94),FColor(184,157,116),
        FColor(117,127,139),FColor(67,77,91),FColor(55,100,92),FColor(151,86,75),FColor(151,202,204)};
    static_assert(UE_ARRAY_COUNT(Colors)==static_cast<int32>(T::Count),"Every study tone needs a color");
    const int32 Index=FMath::Clamp(static_cast<int32>(Tone),0,static_cast<int32>(UE_ARRAY_COUNT(Colors))-1);
    return FLinearColor(Colors[Index]);
}
float FMaskyrArtStudy::Roughness(T Tone)
{return Tone==T::Water||Tone==T::FountainSpray?.18f:Tone==T::Metal?.35f:Tone==T::Leather?.65f:.85f;}

void FMaskyrArtStudy::Avatar(int32 Appearance,const FMaskyrGaitPose& P,bool Detail,TArray<FMaskyrStudyPart>& Out)
{
    Out.Reset();
    // The block figures have no townsfolk costumes.
    Appearance=MaskyrLooks::Borrow(Appearance,8);
    const T Coat=Appearance>=4&&Appearance<8?static_cast<T>(static_cast<int32>(T::Merchant)+Appearance-4):static_cast<T>(FMath::Clamp(Appearance,0,3));
    const double B=P.Bob+P.Breath;
    // Fixed human proportions for all roles; origin at capsule centre (100cm).
    Part(Out,S::Box,Coat,FVector(0,0,29+B),FVector(30,43,48),FRotator(0,0,P.BodyRoll));
    Part(Out,S::Sphere,T::Skin,FVector(0,0,70+B),FVector(24,22,29),FRotator(0,P.HeadYaw,0));
    Part(Out,S::Box,T::Leather,FVector(0,0,3+B),FVector(33,45,9));
    for(int32 Side:{-1,1})
    {
        const double Leg=Side*P.Leg,Arm=Side*P.Arm+(Side==P.GestureSide?P.GestureArm:0);
        const FVector Hip(0,Side*11,-2+B),Shoulder(0,Side*26,47+B);
        const double Knee=Leg>0?P.Knee*FMath::Abs(Leg)/45.0:0;
        const double Elbow=P.Elbow*(.45+.55*FMath::Abs(Arm)/30.0)+(Side==P.GestureSide?P.GestureElbow:0);
        if(Detail)
        {
            Limb(Out,Hip,37,17,Leg,Coat);
            const FVector Shin=End(Hip,37,Leg);
            Limb(Out,Shin,35,13,Leg-Knee,T::Leather);
            const FVector Foot=End(Shin,35,Leg-Knee);
            Part(Out,S::Box,T::Leather,Foot+FVector(5,0,-5),FVector(24,15,12));
            Limb(Out,Shoulder,25,14,Arm,Coat);
            const FVector Forearm=End(Shoulder,25,Arm);
            Limb(Out,Forearm,24,12,Arm+Elbow,T::Linen);
            Part(Out,S::Sphere,T::Skin,End(Forearm,24,Arm+Elbow),FVector(12,10,13));
        }
        else
        {
            Limb(Out,Hip,73,17,Leg,Coat);
            Limb(Out,Shoulder,48,13,Arm,Coat);
        }
    }
    // Silhouettes vary by public appearance only; never by NPC/player identity.
    switch(Appearance)
    {
        case 0:
            Part(Out,S::Cylinder,Coat,FVector(0,0,84+B),FVector(33,33,8),FRotator(0,P.HeadYaw,0));
            if(Detail)Part(Out,S::Box,T::Linen,FVector(0,0,55+B),FVector(33,42,8));
            break;
        case 1:
            Part(Out,S::Box,T::Leather,FVector(-12,23,5+B),FVector(18,18,23));
            if(Detail)for(int32 I=0;I<3;++I)
                Part(Out,S::Cylinder,T::Metal,FVector(13,-15+I*12,8+B),FVector(7,7,17));
            break;
        case 2:
            Part(Out,S::Box,T::Leather,FVector(0,0,45+B),FVector(36,58,14));
            if(Detail)Part(Out,S::Box,T::Metal,FVector(17,0,31+B),FVector(4,26,26));
            break;
        case 3:
            Part(Out,S::Sphere,Coat,FVector(-4,0,75+B),FVector(30,30,34));
            if(Detail)Part(Out,S::Box,Coat,FVector(-17,0,20+B),FVector(6,47,63));
            break;
        case 4:
            Part(Out,S::Cylinder,Coat,FVector(0,0,85+B),FVector(43,43,5));
            if(Detail)Part(Out,S::Sphere,T::Leather,FVector(-9,23,1+B),FVector(17,19,21));
            break;
        case 5:
            Part(Out,S::Cylinder,Coat,FVector(0,0,90+B),FVector(24,25,19));
            if(Detail)Part(Out,S::Box,T::Leather,FVector(13,-22,5+B),FVector(8,19,24));
            break;
        case 6:
            Part(Out,S::Box,T::Leather,FVector(16,0,10+B),FVector(5,35,43));
            if(Detail)Part(Out,S::Sphere,T::Linen,FVector(0,0,84+B),FVector(26,25,11));
            break;
        case 7:
            Part(Out,S::Sphere,Coat,FVector(-3,0,83+B),FVector(34,32,20));
            if(Detail)Part(Out,S::Box,T::Cloth,FVector(-5,0,45+B),FVector(35,52,15));
            break;
    }
}
const TArray<FMaskyrStudyObstacle>& FMaskyrArtStudy::Obstacles()
{
    static const TArray<FMaskyrStudyObstacle> Layout={
        {{0,0,60},{280,280,120}},{{-980,-400,250},{260,300,500}},{{980,-400,250},{260,300,500}},
        {{-980,400,250},{260,300,500}},{{980,400,250},{260,300,500}},
        {{-450,-700,55},{240,140,110}},{{450,700,55},{240,140,110}},
        {{-1200,0,100},{40,2040,200}},{{1200,0,100},{40,2040,200}},
        {{0,-1000,100},{2440,40,200}},{{0,1000,100},{2440,40,200}}};
    return Layout;
}
void FMaskyrArtStudy::Courtyard(bool bCourtyard,TArray<FMaskyrStudyPart>& Out)
{
    Out.Reset();
    Part(Out,S::Box,T::Paving,FVector(0,0,-23),FVector(2440,2040,40));
    // Instanced paving, small deterministic height variation below walk plane.
    for(int32 X=0;X<24;++X)for(int32 Y=0;Y<20;++Y)
    {
        const double Z=-4-(X*17+Y*13)%3;
        Part(Out,S::Box,(X+Y)%7==0?T::Stone:T::Paving,
            FVector(-1150+100*X,-950+100*Y,Z),FVector(97,97,5));
    }
    if(!bCourtyard)return;
    const auto& Layout=Obstacles();
    for(int32 I=0;I<Layout.Num();++I)
    {
        const auto& B=Layout[I];
        if(I==0)continue; // basin is modeled below, not a solid block over the water
        Part(Out,S::Box,I>=7?T::Stone:I>=5?T::Wood:T::Plaster,B.Center,B.Size);
        if(I>=1&&I<=4)
        {
            // Facade trim lies within the authoritative rectangular obstacle.
            for(double H:{60.0,245.0,475.0})
                Part(Out,S::Box,T::Stone,FVector(B.Center.X,B.Center.Y,H),FVector(260,300,14));
            for(int32 Side:{-1,1})
            {
                const double FaceX=B.Center.X+Side*126;
                Part(Out,S::Box,T::Wood,FVector(FaceX,B.Center.Y,135),FVector(8,110,220));
                for(int32 J:{-1,1})
                {
                    Part(Out,S::Box,T::Stone,FVector(FaceX,B.Center.Y+J*75,352),FVector(8,32,118));
                    Part(Out,S::Box,T::Wood,FVector(FaceX,B.Center.Y+J*75,352),FVector(9,24,94));
                }
                // Decorative arch voussoirs over the panel, not a traversable opening.
                for(int32 J=0;J<9;++J)
                {
                    const double A=PI*J/8;
                    Part(Out,S::Box,T::Stone,FVector(FaceX,B.Center.Y+FMath::Cos(A)*76,235+FMath::Sin(A)*76),
                        FVector(8,31,25),FRotator(0,0,FMath::RadiansToDegrees(A)-90));
                }
            }
        }
        if(I==5||I==6)
        {
            for(int32 J=-1;J<=1;++J)
                Part(Out,S::Box,J==0?T::Linen:T::Cloth,B.Center+FVector(J*77,0,48),FVector(77,138,8));
        }
    }
    // Fountain is a layered study contained in its 2.8m square collision footprint.
    Part(Out,S::Box,T::Stone,FVector(0,0,20),FVector(280,280,40));
    for(int32 Side:{-1,1})
    {
        Part(Out,S::Box,T::Stone,FVector(Side*125,0,80),FVector(30,280,80));
        Part(Out,S::Box,T::Stone,FVector(0,Side*125,80),FVector(220,30,80));
    }
    Part(Out,S::Box,T::Water,FVector(0,0,91),FVector(220,220,4));
    Part(Out,S::Cylinder,T::Stone,FVector(0,0,75),FVector(54,54,90));
    Part(Out,S::Cylinder,T::Stone,FVector(0,0,111),FVector(110,110,14));
}
