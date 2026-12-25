#include "MaskyrPiazzaLife.h"
#include "MaskyrStudyStage.h"
#include "MaskyrVerticalWire.h"
#include "MaskyrFountainFlow.h"
#include "Math/RotationMatrix.h"

namespace
{
    using S=EMaskyrStudyShape;
    using T=EMaskyrStudyTone;
    void BirdPart(AMaskyrStudyStage& Stage,const FTransform& World,S Shape,T Tone,
        const FVector& Position,const FVector& Size,const FRotator& Rotation=FRotator::ZeroRotator)
    {
        Stage.AddPart({Shape,Tone,FTransform(Rotation,Position,Size/100.)*World});
    }
    void DrawBird(AMaskyrStudyStage& Stage,const MaskyrPiazzaBirds::Bird& Bird,bool Detail)
    {
        const auto P=Bird.Position();
        const double Peck=Bird.Peck(),Lift=Bird.Height()*100.;
        const FTransform World(FRotator(0,Bird.Heading*180./PI,0),FVector(P.X*100.,P.Y*100.,5.+Lift));
        auto Part=[&](S Shape,T Tone,const FVector& Center,const FVector& Size,
            const FRotator& Rotation=FRotator::ZeroRotator)
        {BirdPart(Stage,World,Shape,Tone,Center,Size,Rotation);};
        Part(S::Sphere,T::BirdFeather,FVector(0,0,18),FVector(32,19,21),FRotator(-8,0,0));
        Part(S::Sphere,T::BirdWing,FVector(-19,0,17),FVector(18,13,5),FRotator(-10,0,0));
        Part(S::Sphere,T::BirdNeck,FVector(10+3*Peck,0,23-6*Peck),FVector(13,13,17),FRotator(25,0,0));
        Part(S::Sphere,T::BirdFeather,FVector(15+4*Peck,0,29-10*Peck),FVector(13,12,13));
        if(Detail)
        {
            Part(S::Sphere,T::BirdFoot,FVector(22+4*Peck,0,27-10*Peck),FVector(7,4,4),FRotator(-12,0,0));
            for(int32 Side:{-1,1})
            {
                Part(S::Sphere,T::Leather,FVector(19+4*Peck,Side*5.2,30-10*Peck),FVector(2.4,2.4,2.4));
                Part(S::Cylinder,T::BirdFoot,FVector(1,Side*4,7),FVector(2.4,2.4,10));
                Part(S::Sphere,T::BirdFoot,FVector(4,Side*4,2),FVector(9,4,3));
            }
        }
        for(int32 Side:{-1,1})
        {
            const double Roll=Bird.Flying?Side*55.*FMath::Sin(Bird.Clock*32.):0.;
            const FRotator WingRotation(0,0,Roll);
            const FVector Joint(-2,Side*5,21);
            const FVector Center=Joint+WingRotation.RotateVector(FVector(-4,Side*5,0));
            Part(S::Sphere,T::BirdWing,Center,FVector(25,12,8),WingRotation);
            if(Detail)
            {
                const FVector Stripe=Center+WingRotation.RotateVector(FVector(-1,0,3));
                Part(S::Sphere,T::BirdFeather,Stripe,FVector(4,10,2),WingRotation);
            }
        }
    }
    void DrawFountain(AMaskyrStudyStage& Stage,const FVector& View,double Now,MaskyrPiazzaBirds::Point Middle)
    {
        if(FVector::DistSquared(View,FVector(Middle.X*100.,Middle.Y*100.,150))>2400.*2400.)return;
        for(std::size_t I=0;I<MaskyrFountainFlow::Count;++I)
        {
            const auto P=MaskyrFountainFlow::Sample(I,Now);
            if(P.Width<=0.||P.Length<=0.)continue;
            const FVector Velocity(P.VX,P.VY,P.VZ);
            const FRotator Rotation=FRotationMatrix::MakeFromZ(Velocity.GetSafeNormal()).Rotator();
            Stage.AddPart({S::Sphere,T::FountainSpray,FTransform(Rotation,
                FVector((Middle.X+P.X)*100.,(Middle.Y+P.Y)*100.,P.Z*100.),FVector(P.Width,P.Width,P.Length))});
        }
    }
}

void FMaskyrPiazzaLife::Draw(AMaskyrStudyStage& Stage,const FMaskyrVerticalObservation& Frame,
    const FVector& View,double Dt,double Now)
{
    DrawFountain(Stage,View,Now,Middle);
    if(!bReady)
    {
        using namespace MaskyrPiazzaBirds;
        for(std::size_t I=0;I<Birds.size();++I)
            if(bAroundPeacock)Birds[I].Reset(I,{Middle.X+PeacockOffsets[I].X,Middle.Y+PeacockOffsets[I].Y});
            else Birds[I].Reset(I);
        bReady=true;
    }
    // Only public visibility and position affect the flock. Every figure is treated alike.
    TArray<MaskyrPiazzaBirds::Point,TInlineAllocator<8>> People;
    for(const auto& Body:Frame.Bodies)
        if(Body.bVisible&&!Body.Position.ContainsNaN()&&FMath::Abs(Body.Position.Z)<1.4)
            People.Add({Body.Position.X,Body.Position.Y});
    for(auto& Bird:Birds)
    {
        Bird.Advance(Dt,People.GetData(),People.Num());
        const auto P=Bird.Position();
        const double Distance=FVector::Dist(View,FVector(P.X*100.,P.Y*100.,5.));
        if(Distance<3500.)DrawBird(Stage,Bird,Distance<1400.);
    }
}
