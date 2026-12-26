#include "MaskyrPracticeView.h"
#include "MaskyrPursuit.h"
#include "Camera/CameraComponent.h"
#include "Engine/World.h"

// What the player looks at, what the keys do to it and where each prompt hangs (#354, #355).

void AMaskyrPracticeView::ClearPrompts()
{
    PromptList.Reset();Looked=MaskyrFocus::Spot();FocusCount=0;
}

void AMaskyrPracticeView::UpdatePrompts(const FMaskyrVerticalBody& Own,double Now)
{
    using namespace MaskyrFocus;
    using MaskyrUi::Icon;
    const Spot Last=Looked;
    ClearPrompts();
    const auto& Frame=VerticalLatest.GetValue();
    if(!Frame.bAlive||Frame.StunnedUntil>Frame.Tick)return;
    const Point Feet{Own.Position.X,Own.Position.Y,Own.Position.Z};
    const Point Eye{Camera->GetComponentLocation().X*.01,Camera->GetComponentLocation().Y*.01,Camera->GetComponentLocation().Z*.01};
    const Point Look{Camera->GetForwardVector().X,Camera->GetForwardVector().Y,Camera->GetForwardVector().Z};
    const auto Metres=[](const Point& P){return FVector(P.X,P.Y,P.Z)*100.;};
    // Centimetres in the world, from a point around the player given in metres.
    const auto Beside=[&Own](double Ahead,double Up)
    {return Own.Position*100.+FVector(Own.Facing.X*Ahead,Own.Facing.Y*Ahead,Up)*100.;};
    const auto Show=[this](const FVector& Anchor,const Option* Rows,int32 Count,float Urgency=0.f)
    {
        if(Count<=0)return;
        FMaskyrPrompt Prompt;Prompt.Anchor=Anchor;Prompt.Count=FMath::Min(Count,3);Prompt.Urgency=Urgency;
        for(int32 I=0;I<Prompt.Count;++I)Prompt.Rows[I]=Rows[I];
        PromptList.Add(Prompt);
    };
    const bool bResting=SeatState==2||SeatState==4;

    // The thing looked at, when on one's feet: the server walks to it.
    if(!bResting&&Own.Motion==TEXT("grounded"))
    {
        TArray<Spot,TInlineAllocator<64>> Spots;
        Spot Each;Option Rows[3];
        const auto Offer=[&](bool bFound)
        {
            if(!bFound)return;
            const int32 Count=Options(Each,Rows);
            // A load in the hands goes through no window.
            if(Count>0&&!(bCarryingLoose&&(Each.What==Kind::Rim||Each.What==Kind::Hold)))Spots.Add(Each);
        };
        for(const auto& V:DoorVisuals)
            Offer(DoorSpot(V.Door,Feet,Frame.OpenDoors.Contains(V.Door.Id),V.Door.Night&&Frame.Tick>=EveningTick,Each));
        if(bFacadeWindows)
            for(const auto& W:WindowVisuals)
                Offer(WindowSpot(W.Id,W.Origin.X*.01,W.Origin.Y*.01,W.Origin.Z*.01,W.Normal.X,W.Normal.Y,Feet,
                    Frame.OpenWindows.Contains(W.Id),Each));
        for(const auto& P:Pulleys)
            Offer(PulleySpot(P.Id,{P.Foot.X,P.Foot.Y,P.Foot.Z},Feet,Now-P.RiddenAt>=MaskyrPursuit::RecoverySeconds,Each));
        if(!bCarryingLoose)
            for(const auto& M:Frame.Movables)
                if(M.Id<10000&&M.State==TEXT("resting"))Offer(ThingSpot(M.Id,{M.Position.X,M.Position.Y,M.Position.Z},Feet,Each));
        for(int32 I=0;I<Ledges.Num();++I)
        {
            const auto& L=Ledges[I];
            const Point A{L.A.X,L.A.Y,L.A.Z},B{L.B.X,L.B.Y,L.B.Z};
            // The server names an edge by its place in the list, from one.
            Offer(L.Hold?HoldSpot(I+1,A,B,L.Outward.X,L.Outward.Y,Feet,Each):RimSpot(I+1,A,B,L.Outward.X,L.Outward.Y,Feet,Each));
        }
        if(SeatState==1||SeatState==3)
        {
            Each={SeatState==1?Kind::Seat:Kind::Bed,1,{SeatAt.X,SeatAt.Y,SeatAt.Z+.7},
                Far(Feet.X,Feet.Y,SeatAt.X,SeatAt.Y),false,false,true};
            Offer(true);
        }
        if(bNearGuard&&Frame.HouseholdHint==1)
            for(const auto& V:DoorVisuals)
                if(V.Door.Guarded&&FMath::Abs(Feet.Z-V.Door.Floor)<.5&&Far(Feet.X,Feet.Y,V.Door.X,V.Door.Y)<4.5)
                {
                    Each={Kind::Guard,V.Door.Id,{V.Door.X,V.Door.Y,V.Door.Floor+1.45},Far(Feet.X,Feet.Y,V.Door.X,V.Door.Y),false,false,true};
                    Offer(true);
                }
        const FVector Head=Own.Position*100.+FVector(0,0,150);
        const int32 Chosen=Choose(Spots.GetData(),Spots.Num(),Eye,Look,Last.What,Last.Id,[&](const Spot& S)
        {
            // A hatch is worked through the floor it lies in.
            if(S.What==Kind::Hatch)return true;
            const FVector To=Metres(S.Anchor),Short=To+(Head-To).GetSafeNormal()*30.;
            return !DoorInTheWay(Head*.01,Short*.01)&&!GetWorld()->LineTraceTestByChannel(Head,Short,ECC_Visibility);
        });
        if(Chosen>=0)
        {
            Looked=Spots[Chosen];
            Option All[3];const int32 Count=Options(Looked,All);
            for(int32 I=0;I<Count;++I)
                if(!bCarryingLoose||(All[I].Send!=Use::WindowThrough&&All[I].Send!=Use::WindowLeap))FocusRows[FocusCount++]=All[I];
            Show(Metres(Looked.Anchor),FocusRows,FocusCount);
        }
    }

    // What needs no looking for: the state the body is in.
    const bool bThing=PromptList.Num()>0;
    if(bResting)
    {
        const Option Up{Press::Take,Use::None,Icon::Chair,Say::GetUp};
        Show(Beside(.2,1.3),&Up,1);
    }
    else if(Own.Motion==TEXT("hanging")||Own.Motion==TEXT("traversing"))
    {
        const auto* Window=bWindowHang&&NearbyWindow>0?
            WindowVisuals.FindByPredicate([this](const FWindowVisual& W){return W.Id==NearbyWindow;}):nullptr;
        if(Window)
        {
            Option Rows[3];
            const int32 Count=Options({Kind::Sill,NearbyWindow,{},0.,bNearbyWindowOpen,bNearbyWindowLocked,true},Rows);
            Show(Window->Origin+Window->Normal*15.+FVector(0,0,135),Rows,Count);
        }
        else if(Own.Motion==TEXT("hanging")||bWindowHang)
        {
            const Option Rows[2]={{Press::Jump,Use::None,Icon::Climb,Say::ClimbUp},{Press::Hang,Use::None,Icon::Drop,Say::LetGo}};
            Show(Beside(0,1.9),Rows,2);
        }
        // A hatch is also worked from the stair under it.
        else if(NearbyDoor>0&&bNearbyHatch)
            if(const auto* V=DoorVisuals.FindByPredicate([this](const FDoorVisual& D){return D.Door.Id==NearbyDoor;}))
            {
                Option Rows[3];
                const int32 Count=Options({Kind::Hatch,NearbyDoor,{},0.,bNearbyDoorOpen,false,true},Rows);
                Show(FVector(V->Door.X,V->Door.Y,V->Door.Floor+V->Door.Height)*100.,Rows,Count);
            }
    }
    else if(Own.Motion==TEXT("grounded")&&!bThing)
    {
        if(!bFacadeWindows&&NearbyWindow>0)
        {
            if(const auto* Window=WindowVisuals.FindByPredicate([this](const FWindowVisual& W){return W.Id==NearbyWindow;}))
            {
                const Option Row{Press::Take,Use::None,Icon::Window,bNearbyWindowOpen?Say::ShutWindow:Say::OpenWindow};
                Show(Window->Origin+FVector(0,0,150),&Row,1);
            }
        }
        else if(bCarryingLoose)
        {
            const Option Rows[2]={{Press::Take,Use::None,Icon::Drop,Say::Drop},{Press::Strike,Use::None,Icon::Throw,Say::Throw}};
            Show(Beside(.6,1.1),Rows,2);
        }
        else if(Frame.HouseholdHint==1)
        {
            const Option Row{Press::Take,Use::None,Icon::Key,bNearGuard?Say::AskGuard:Say::AskSteward};
            Show(Beside(.3,1.2),&Row,1);
        }
        else if(NearbyDropLink)
        {
            const Option Row{Press::Hang,Use::None,Icon::Drop,Say::Descend};
            Show(Beside(.6,.3),&Row,1);
        }
        else if(NearbyClimbLink)
        {
            const Option Rows[2]={{Press::Jump,Use::None,Icon::Climb,Say::ClimbUp},{Press::Route,Use::None,Icon::Enter,Say::Traverse}};
            Show(Beside(.6,1.4),Rows,2);
        }
        else if(EdgeHintState==2)
        {
            const Option Row{Press::Hang,Use::None,Icon::Hang,Say::HangDown};
            Show(Beside(.6,.3),&Row,1);
        }
        else if(NearbyLink)
        {
            const Option Row{Press::Route,Use::None,Icon::Enter,Say::Traverse};
            Show(Beside(.6,1.2),&Row,1);
        }
    }

    // People: a blow to parry, one to give, or company.
    const auto Person=[&](int32 Id,double Up,const Option& Row,float Urgency=0.f)
    {
        const auto* V=Visuals.Find(Id);
        if(V&&V->bVisible)Show(V->Position+FVector(0,0,Up),&Row,1,Urgency);
    };
    if(Frame.IncomingUntil>Frame.Tick)
        Person(Own.Id,85,{Press::Parry,Use::None,Icon::Shield,Say::Parry},FMath::Max(.001f,IncomingFraction()));
    else if(bStrikeHint&&!bCarryingLoose)Person(LockedId,25,{Press::Strike,Use::None,Icon::Blade,Say::Strike});
    else if(bDropStrikeHint&&!bCarryingLoose)Person(DropStrikeId,40,{Press::Strike,Use::None,Icon::Blade,Say::StrikeAbove});
    else if(Frame.bSocial)Person(Own.Id,45,{Press::Social,Use::None,Icon::Leave,Say::Leave});
    else if(SocialCandidate&&!bThing)
    {
        // Only for somebody looked at: in a crowd there is always somebody within reach.
        const auto* V=Visuals.Find(SocialCandidate);
        if(V&&V->bVisible&&Score(Eye,Look,{Kind::Guard,SocialCandidate,{V->Position.X*.01,V->Position.Y*.01,V->Position.Z*.01},0.})>=0.)
            Person(SocialCandidate,35,{Press::Social,Use::None,Icon::Talk,Say::Talk});
    }
}
