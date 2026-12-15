#pragma once
#include "CoreMinimal.h"
#include "MaskyrVerticalWire.h"

enum class EMaskyrContextHint:uint8 {None,Explore,Social,Leave,Traverse,Strike,Parry,Stunned,Respawn};
struct FMaskyrHudLayout
{
    float Scale=1,Margin=16,PanelWidth=300;
};
// Private, presentation-only feedback. Never marks a public figure as a player or civilian.
struct FMaskyrScorePulse
{
    int32 Delta=0,Previous=0;
    double Started=0;
    bool bReady=false;
    void Reset(){*this=FMaskyrScorePulse();}
    void Observe(int32 Score,double Now)
    {
        if(bReady&&Score!=Previous){Delta=static_cast<int32>(FMath::Clamp(static_cast<int64>(Score)-Previous,static_cast<int64>(-100000),static_cast<int64>(100000)));Started=Now;}
        Previous=Score;bReady=true;
    }
    float Opacity(double Now)const
    {return Delta&&Now>=Started?static_cast<float>(FMath::Clamp(1.-(Now-Started)/2.5,0.,1.)):0.f;}
};
struct FMaskyrIncomingCue
{
    int32 Start=0,Deadline=0;
    void Reset(){Start=Deadline=0;}
    void Observe(int32 Tick,int32 Until,bool bAlive)
    {
        if(!bAlive||Until<=Tick){Reset();return;}
        if(Until!=Deadline){Start=Tick;Deadline=Until;}
    }
    float Fraction(int32 Tick)const
    {
        return Deadline>Start?FMath::Clamp(static_cast<float>(Deadline-Tick)/(Deadline-Start),0.f,1.f):0.f;
    }
};
class FMaskyrPresentation
{
public:
    static EMaskyrContextHint Hint(const FMaskyrVerticalObservation& F,bool Social,bool Traverse,bool Strike)
    {
        using H=EMaskyrContextHint;
        if(F.State!=TEXT("running"))return H::None;
        if(!F.bAlive)return H::Respawn;
        if(F.StunnedUntil>F.Tick)return H::Stunned;
        if(F.IncomingUntil>F.Tick)return H::Parry;
        if(F.bSocial)return H::Leave;
        if(Traverse)return H::Traverse;
        if(Strike)return H::Strike;
        return Social?H::Social:H::Explore;
    }
    static bool TrainingCaptureReady(const FMaskyrVerticalObservation& F,int32 Look,int32 Palette,bool bSkinned,const FVector& Start)
    {
        if(!bSkinned||F.State!=TEXT("running")||!F.bAlive||F.Tick<120||F.Tick>600||F.Ack<20||
           F.Bodies.Num()!=28||Look<0||Look>7||(Palette!=4&&Palette!=6&&Palette!=8)||Start.ContainsNaN())return false;
        const auto* Own=F.Bodies.FindByPredicate([&F](const FMaskyrVerticalBody& B){return B.Id==F.OwnId;});
        if(!Own||!Own->bVisible||Own->Appearance!=Look||Own->Position.ContainsNaN())return false;
        const double Distance=FVector::Dist(Start,Own->Position);
        if(Distance<.3||Distance>15)return false;
        TSet<int32> Looks;
        for(const auto& B:F.Bodies){if(B.Appearance<0||B.Appearance>7)return false;Looks.Add(B.Appearance);}
        return Looks.Num()==Palette;
    }
    static FString Clock(int32 Ms)
    {
        const int32 Seconds=FMath::Clamp(Ms,0,480000)/1000+(Ms>0&&Ms<480000&&Ms%1000?1:0);
        return FString::Printf(TEXT("%02d:%02d"),Seconds/60,Seconds%60);
    }
    static FMaskyrHudLayout Layout(float W,float H)
    {
        const float S=FMath::Clamp(FMath::Min(W/1280.f,H/720.f),.55f,1.5f);
        const float M=18*S;
        return {S,M,FMath::Min(320*S,FMath::Max(0.f,W-2*M))};
    }
};
