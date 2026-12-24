#pragma once
#include "CoreMinimal.h"
#include "MaskyrVerticalWire.h"
#include "MaskyrLooks.h"

enum class EMaskyrContextHint:uint8 {None,Explore,Social,Leave,Traverse,Strike,Parry,Stunned,Respawn};
struct FMaskyrHudLayout
{
    float Scale=1,Margin=16,PanelWidth=300;
};
enum class EMaskyrGameMenuAction:uint8
{
    None,PreviousCharacter,NextCharacter,Palette,Difficulty,Mode,StartTraining,Options,Exit,
    Quality,FrameLimit,VSync,Sensitivity,Hints,CloseOptions,Language
};
// The sections of the home screen. Account signs out, or goes back to the start screen as a guest.
enum class EMaskyrHomeTab:uint8 {Play,Profile,Statistics,History,Settings,Account};
enum class EMaskyrHomeMenuAction:uint8 {None,SignIn,LocalTest};
struct FMaskyrMenuRect
{
    float X=0,Y=0,Width=0,Height=0;
    bool Contains(float PointX,float PointY)const
    {
        return PointX>=X&&PointX<=X+Width&&PointY>=Y&&PointY<=Y+Height;
    }
};
struct FMaskyrGameMenuLayout
{
    float Scale=1,Margin=16,PanelX=0,PanelY=0,PanelWidth=0,PanelHeight=0;
    float OptionsWidth=0,OptionsHeight=0;
    FMaskyrMenuRect PreviousCharacter,NextCharacter,Palette,Difficulty,Mode,Start,Options,Exit;
    FMaskyrMenuRect Quality,FrameLimit,VSync,Sensitivity,Hints,Language,CloseOptions;
    EMaskyrGameMenuAction MainActionAt(float X,float Y)const
    {
        if(PreviousCharacter.Contains(X,Y))return EMaskyrGameMenuAction::PreviousCharacter;
        if(NextCharacter.Contains(X,Y))return EMaskyrGameMenuAction::NextCharacter;
        if(Palette.Contains(X,Y))return EMaskyrGameMenuAction::Palette;
        if(Difficulty.Contains(X,Y))return EMaskyrGameMenuAction::Difficulty;
        if(Mode.Contains(X,Y))return EMaskyrGameMenuAction::Mode;
        if(Start.Contains(X,Y))return EMaskyrGameMenuAction::StartTraining;
        if(Options.Contains(X,Y))return EMaskyrGameMenuAction::Options;
        if(Exit.Contains(X,Y))return EMaskyrGameMenuAction::Exit;
        return EMaskyrGameMenuAction::None;
    }
    EMaskyrGameMenuAction OptionsActionAt(float X,float Y)const
    {
        if(Quality.Contains(X,Y))return EMaskyrGameMenuAction::Quality;
        if(FrameLimit.Contains(X,Y))return EMaskyrGameMenuAction::FrameLimit;
        if(VSync.Contains(X,Y))return EMaskyrGameMenuAction::VSync;
        if(Sensitivity.Contains(X,Y))return EMaskyrGameMenuAction::Sensitivity;
        if(Hints.Contains(X,Y))return EMaskyrGameMenuAction::Hints;
        if(Language.Contains(X,Y))return EMaskyrGameMenuAction::Language;
        if(CloseOptions.Contains(X,Y))return EMaskyrGameMenuAction::CloseOptions;
        return EMaskyrGameMenuAction::None;
    }
};
struct FMaskyrHomeTabs
{
    int32 Count=0;
    EMaskyrHomeTab Tab[6]={};
    FMaskyrMenuRect Rect[6];
    int32 IndexAt(float X,float Y)const
    {
        for(int32 I=0;I<Count;++I)if(Rect[I].Contains(X,Y))return I;
        return INDEX_NONE;
    }
};
struct FMaskyrHomeMenuLayout
{
    float Scale=1,Margin=16,PanelX=0,PanelY=0,PanelWidth=0;
    FMaskyrMenuRect SignIn,LocalTest;
    EMaskyrHomeMenuAction ActionAt(float X,float Y)const
    {
        if(SignIn.Contains(X,Y))return EMaskyrHomeMenuAction::SignIn;
        if(LocalTest.Contains(X,Y))return EMaskyrHomeMenuAction::LocalTest;
        return EMaskyrHomeMenuAction::None;
    }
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
// Tells the owner when the contract moves to somebody else.
struct FMaskyrTargetNotice
{
    int32 Look=-1;
    double Started=-100;
    void Reset(){*this=FMaskyrTargetNotice();}
    void Observe(int32 Appearance,double Now)
    {
        if(Appearance<0)return;
        if(Look>=0&&Appearance!=Look)Started=Now;
        Look=Appearance;
    }
    float Opacity(double Now)const
    {return Now>=Started?static_cast<float>(FMath::Clamp(Started+3.5-Now,0.,1.)):0.f;}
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
    // Four players and the district's civilians, shopkeepers and household included.
    static constexpr int32 DistrictBodies=57;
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
           F.Bodies.Num()!=DistrictBodies||Look<0||Look>7||(Palette!=4&&Palette!=6&&Palette!=8)||Start.ContainsNaN())return false;
        const auto* Own=F.Bodies.FindByPredicate([&F](const FMaskyrVerticalBody& B){return B.Id==F.OwnId;});
        if(!Own||!Own->bVisible||Own->Appearance!=Look||Own->Position.ContainsNaN()||
           Own->Motion!=TEXT("grounded")||Own->Speed<4.9f||Own->Speed>5.1f||
           Own->Facing.X<.99f||FMath::Abs(Own->Facing.Y)>.1f)return false;
        const double Distance=FVector::Dist(Start,Own->Position);
        if(Distance<.3||Distance>15)return false;
        TSet<int32> Looks;
        for(const auto& B:F.Bodies)
        {
            if(!MaskyrLooks::Allowed(B.Appearance,8))return false;
            if(!MaskyrLooks::IsRole(B.Appearance))Looks.Add(B.Appearance);
        }
        return Looks.Num()==Palette;
    }
    static FString Clock(int32 Ms)
    {
        const int32 Seconds=FMath::Clamp(Ms,0,480000)/1000+(Ms>0&&Ms<480000&&Ms%1000?1:0);
        return FString::Printf(TEXT("%02d:%02d"),Seconds/60,Seconds%60);
    }
    // Only the owner receives the confirmed protection window. The short
    // follow-through is cosmetic and never changes simulation timing.
    static float EliminationPhase(int32 Tick,int32 Until,float Offset)
    {
        if(Until<=Tick||Until>Tick+60||!FMath::IsFinite(Offset))return -1.f;
        const float Age=(static_cast<float>(Tick-(Until-60))+FMath::Clamp(Offset,0.f,1.f))/30.f;
        if(Age<0.f||Age>=.55f)return -1.f;
        const float T=Age/.55f;
        return .66f+.34f*(1.f-(1.f-T)*(1.f-T));
    }
    static float StrikeCameraPulse(float Phase)
    {
        if(!FMath::IsFinite(Phase)||Phase<0||Phase>1)return 0;
        constexpr float Peak=.66f;
        const float T=Phase<=Peak?Phase/Peak:(1.f-Phase)/(1.f-Peak);
        return T*T*(3.f-2.f*T);
    }
    static FMaskyrHudLayout Layout(float W,float H)
    {
        const float S=FMath::Clamp(FMath::Min(W/1280.f,H/720.f),.55f,1.5f);
        const float M=18*S;
        return {S,M,FMath::Min(320*S,FMath::Max(0.f,W-2*M))};
    }
    static FMaskyrGameMenuLayout GameMenu(float W,float H)
    {
        const auto Hud=Layout(W,H);
        const float U=Hud.Scale,Left=Hud.Margin,Top=H*.12f,RowWidth=FMath::Max(0.f,W-2*Left);
        const float Width=FMath::Min(RowWidth,460*U),ButtonWidth=34*U,Gap=8*U,BottomWidth=(Width-48*U-Gap)*.5f;
        const auto Rect=[&](float X,float Y,float RectWidth,float RectHeight)
        {return FMaskyrMenuRect{X,Y,RectWidth,RectHeight};};
        FMaskyrGameMenuLayout Result;
        Result.Scale=U;Result.Margin=Hud.Margin;Result.PanelX=Left;Result.PanelY=Top;
        Result.PanelWidth=Width;Result.PanelHeight=464*U;
        Result.OptionsWidth=FMath::Min(RowWidth,500*U);Result.OptionsHeight=350*U;
        Result.PreviousCharacter=Rect(Left+20*U,Top+207*U,ButtonWidth,32*U);
        Result.NextCharacter=Rect(Left+Width-20*U-ButtonWidth,Top+207*U,ButtonWidth,32*U);
        Result.Palette=Rect(Left+20*U,Top+248*U,Width-40*U,30*U);
        Result.Difficulty=Rect(Left+20*U,Top+282*U,Width-40*U,30*U);
        Result.Mode=Rect(Left+20*U,Top+316*U,Width-40*U,30*U);
        Result.Start=Rect(Left+20*U,Top+359*U,Width-40*U,38*U);
        Result.Options=Rect(Left+20*U,Top+409*U,BottomWidth,34*U);
        Result.Exit=Rect(Left+20*U+BottomWidth+Gap,Top+409*U,BottomWidth,34*U);
        const float OptionsX=Left+14*U,OptionsW=Result.OptionsWidth-28*U;
        Result.Quality=Rect(OptionsX,Top+58*U,OptionsW,34*U);
        Result.FrameLimit=Rect(OptionsX,Top+97*U,OptionsW,34*U);
        Result.VSync=Rect(OptionsX,Top+136*U,OptionsW,34*U);
        Result.Sensitivity=Rect(OptionsX,Top+175*U,OptionsW,34*U);
        Result.Hints=Rect(OptionsX,Top+214*U,OptionsW,34*U);
        Result.Language=Rect(OptionsX,Top+253*U,OptionsW,34*U);
        Result.CloseOptions=Rect(OptionsX,Top+300*U,OptionsW,34*U);
        return Result;
    }
    // A guest only plays and changes settings; an account also has its profile and results.
    static FMaskyrHomeTabs HomeTabs(float W,float H,bool bGuest)
    {
        using T=EMaskyrHomeTab;
        const auto Hud=Layout(W,H);
        FMaskyrHomeTabs Result;
        const auto Add=[&Result](T Tab){Result.Tab[Result.Count++]=Tab;};
        Add(T::Play);
        if(!bGuest){Add(T::Profile);Add(T::Statistics);Add(T::History);}
        Add(T::Settings);Add(T::Account);
        const float U=Hud.Scale,Gap=6*U;
        const float Width=FMath::Max(0.f,FMath::Min(170*U,(W-2*Hud.Margin-Gap*(Result.Count-1))/Result.Count));
        for(int32 I=0;I<Result.Count;++I)Result.Rect[I]={Hud.Margin+I*(Width+Gap),Hud.Margin,Width,34*U};
        return Result;
    }
    // Where the profile, statistics and history tables are drawn.
    static FMaskyrMenuRect HomePanel(float W,float H)
    {
        const auto Hud=Layout(W,H);
        const float Top=H*.12f;
        return {Hud.Margin,Top,FMath::Max(0.f,FMath::Min(W-2*Hud.Margin,900*Hud.Scale)),FMath::Max(0.f,H-Top-Hud.Margin)};
    }
    static FMaskyrHomeMenuLayout HomeMenu(float W,float H)
    {
        const auto Hud=Layout(W,H);
        const float U=Hud.Scale,Left=Hud.Margin,Top=H*.16f;
        const float Width=FMath::Min(FMath::Max(0.f,W-2*Left),450*U);
        return {U,Hud.Margin,Left,Top,Width,
            FMaskyrMenuRect{Left+20*U,Top+92*U,Width-40*U,42*U},
            FMaskyrMenuRect{Left+20*U,Top+144*U,Width-40*U,42*U}};
    }
};
