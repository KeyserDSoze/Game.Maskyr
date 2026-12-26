#include "MaskyrPracticeView.h"
#include "MaskyrLanguage.h"
#include "MaskyrTalk.h"
#include "MaskyrSkeletalPose.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"

void AMaskyrPracticeView::BuildSeats()
{
    Seats.Reset();Beds.Reset();Chat=FChat();SeatState=0;
    for(const auto& Spot:ActivitySpots)
    {
        if(Spot.Use==MaskyrActivity::Kind::Sleep)Beds.Add(Spot);
        if(Spot.Use!=MaskyrActivity::Kind::Sit)continue;
        FSeat Seat;Seat.Stand=Spot.Stand;Seat.Face=Spot.Face;Seat.Piece=Seats.Num();
        // Seats of one piece are listed together, under a metre apart and facing the same way.
        if(Seats.Num())
        {
            const FSeat& Last=Seats.Last();
            if(FVector::Dist(Last.Stand,Seat.Stand)<1.&&FVector2D::DotProduct(Last.Face,Seat.Face)>.9)Seat.Piece=Last.Piece;
        }
        Seat.Words=Seat.Piece==Seats.Num()?MaskyrTalk::Seed(FMath::RoundToInt32(Seat.Stand.X*10),
            FMath::RoundToInt32(Seat.Stand.Y*10),FMath::RoundToInt32(Seat.Stand.Z*10)):Seats[Seat.Piece].Words;
        Seats.Add(Seat);
    }
}

int32 AMaskyrPracticeView::SeatOf(const FMaskyrVerticalBody& Body) const
{
    if(!Body.bVisible||Body.Motion!=TEXT("grounded"))return -1;
    for(int32 I=0;I<Seats.Num();++I)
        if(MaskyrActivity::AtSeat(Body.Position.X-Seats[I].Stand.X,Body.Position.Y-Seats[I].Stand.Y,
            Body.Position.Z-Seats[I].Stand.Z,Body.Facing.X,Body.Facing.Y,Seats[I].Face.X,Seats[I].Face.Y,Body.Speed))return I;
    return -1;
}

int32 AMaskyrPracticeView::BedOf(const FMaskyrVerticalBody& Body) const
{
    if(!Body.bVisible||Body.Motion!=TEXT("grounded"))return -1;
    for(int32 I=0;I<Beds.Num();++I)
        if(MaskyrActivity::AtSeat(Body.Position.X-Beds[I].Stand.X,Body.Position.Y-Beds[I].Stand.Y,
            Body.Position.Z-Beds[I].Stand.Z,Body.Facing.X,Body.Facing.Y,Beds[I].Face.X,Beds[I].Face.Y,Body.Speed))return I;
    return -1;
}

// Those in company with one another, standing or strolling, found from the nearest one in earshot.
TArray<const FMaskyrVerticalBody*> AMaskyrPracticeView::KnotNear(const FMaskyrVerticalBody& Own) const
{
    const auto InTalk=[this,&Own](const FMaskyrVerticalBody& B)
    {const auto* V=Visuals.Find(B.Id);return B.Id!=Own.Id&&V&&V->bConversing&&V->Seat<0&&V->Bed<0;};
    TArray<const FMaskyrVerticalBody*> Knot;
    const FMaskyrVerticalBody* First=nullptr;double Nearest=MaskyrTalk::Earshot;
    for(const auto& B:VerticalLatest->Bodies)
    {
        const double Distance=FVector::Dist(Own.Position,B.Position);
        if(Distance<Nearest&&InTalk(B)){Nearest=Distance;First=&B;}
    }
    if(!First)return Knot;
    Knot.Add(First);
    // Grown one neighbour at a time; a company holds no more than five.
    for(int32 I=0;I<Knot.Num();++I)
        for(const auto& B:VerticalLatest->Bodies)
            if(Knot.Num()<5&&InTalk(B)&&!Knot.Contains(&B)&&FMaskyrSocialPresentation::Pair(*Knot[I],B))Knot.Add(&B);
    return Knot;
}

// Everything here is read from public poses and the map, the same for every body.
void AMaskyrPracticeView::UpdateChat(const FMaskyrVerticalBody* Own,double Now,APlayerController* PC,bool bListening)
{
    Chat.Line.Reset();Chat.bMine=Chat.bChoices=false;SeatState=0;
    for(auto& Pair:Visuals)Pair.Value.bTalking=false;
    if(!VerticalLatest.IsSet()||VerticalLatest->State!=TEXT("running"))return;
    const int32 Moment=VerticalLatest->Tick;
    // Who sits on each piece, in seat order.
    TMap<int32,TArray<TPair<int32,int32>>> Sitting;
    for(const auto& B:VerticalLatest->Bodies)
        if(const auto* V=Visuals.Find(B.Id);V&&Seats.IsValidIndex(V->Seat)&&B.bVisible)
            Sitting.FindOrAdd(Seats[V->Seat].Piece).Emplace(V->Seat,B.Id);
    const auto Before=[](const FMaskyrVerticalBody& B,const FSeat& Seat)
    {
        const FVector2D Delta(B.Position.X-Seat.Stand.X,B.Position.Y-Seat.Stand.Y);
        return B.bVisible&&FMath::Abs(B.Position.Z-Seat.Stand.Z)<.3&&MaskyrTalk::Before(Delta.X,Delta.Y,Seat.Face.X,Seat.Face.Y)&&
            FVector2D::DotProduct(B.Facing,-Delta.GetSafeNormal())>=.6;
    };
    // Those standing before a piece and facing it are part of its talk.
    TMap<int32,TSet<int32>> Standing;
    for(const auto& Piece:Sitting)
        for(const auto& B:VerticalLatest->Bodies)
        {
            const auto* V=Visuals.Find(B.Id);
            if(!V||V->Seat>=0||B.Speed>.15)continue;
            for(const auto& Taken:Piece.Value)
                if(Before(B,Seats[Taken.Key])){Standing.FindOrAdd(Piece.Key).Add(B.Id);break;}
        }
    for(auto& Piece:Sitting)
    {
        Piece.Value.Sort([](const TPair<int32,int32>& A,const TPair<int32,int32>& B){return A.Key<B.Key;});
        const int32 People=Piece.Value.Num()+(Standing.Contains(Piece.Key)?Standing[Piece.Key].Num():0);
        const int32 Line=MaskyrTalk::LineAt(Seats[Piece.Value[0].Key].Words,Moment);
        if(People>=2&&Line>=0)
            if(auto* V=Visuals.Find(Piece.Value[Line%Piece.Value.Num()].Value))V->bTalking=true;
    }
    if(!Own||!Own->bVisible||!VerticalLatest->bAlive)return;
    const auto* Mine=Visuals.Find(Own->Id);
    const int32 OwnSeat=Mine&&Seats.IsValidIndex(Mine->Seat)?Mine->Seat:-1;
    if(OwnSeat>=0)SeatState=2;
    else if(Mine&&Beds.IsValidIndex(Mine->Bed))SeatState=4;
    else if(Own->Motion==TEXT("grounded"))
    {
        // The nearest free place to rest, as the server chooses it.
        double Reach=2.4;
        const auto Offer=[&](const FVector& Stand,int32 State)
        {
            const double Distance=FVector::Dist(Own->Position,Stand);
            if(FMath::Abs(Own->Position.Z-Stand.Z)>=.2||Distance>Reach)return;
            if(VerticalLatest->Bodies.ContainsByPredicate([Own,&Stand](const FMaskyrVerticalBody& B)
                {return B.Id!=Own->Id&&B.bVisible&&FVector::Dist(B.Position,Stand)<.8;}))return;
            Reach=Distance;SeatState=State;SeatAt=Stand;
        };
        for(const auto& Seat:Seats)Offer(Seat.Stand,1);
        for(const auto& Bed:Beds)Offer(Bed.Stand,3);
    }
    // The talk joined, from the seat or from before it, or else the nearest one overheard.
    int32 Piece=-1;bool bJoined=false;double Nearest=MaskyrTalk::Earshot;
    const auto Others=[&](int32 Each)
    {
        int32 Count=0;
        if(const auto* Taken=Sitting.Find(Each))for(const auto& T:*Taken)if(T.Value!=Own->Id)++Count;
        if(const auto* Up=Standing.Find(Each))Count+=Up->Num()-(Up->Contains(Own->Id)?1:0);
        return Count;
    };
    if(OwnSeat>=0){Piece=Seats[OwnSeat].Piece;bJoined=Others(Piece)>0;Nearest=0;}
    else
        for(const auto& Each:Sitting)
            for(const auto& Taken:Each.Value)
            {
                const FSeat& Seat=Seats[Taken.Key];
                const bool bBefore=Before(*Own,Seat);
                const double Distance=FVector::Dist(Own->Position,Seat.Stand)-(bBefore?MaskyrTalk::Earshot:0.);
                if(Distance<Nearest&&FMath::Abs(Own->Position.Z-Seat.Stand.Z)<1.)
                {Nearest=Distance;Piece=Each.Key;bJoined=bBefore;}
            }
    // Which talk it is, how many others are in it and where their words come from.
    int32 Talk=-1,Company=0;uint32 Words=0;
    TArray<FVector> Mouths;
    const auto* Taken=Piece>=0?Sitting.Find(Piece):nullptr;
    if(Taken&&Taken->Num())
    {
        Talk=Piece;Company=Others(Piece);Words=Seats[(*Taken)[0].Key].Words;
        for(const auto& T:*Taken)Mouths.Add(Seats[T.Key].Stand*100.+FVector(0,0,120));
    }
    else if(OwnSeat<0&&SeatState!=4)
    {
        const TArray<const FMaskyrVerticalBody*> Knot=KnotNear(*Own);
        if(Knot.Num())
        {
            int32 Name=Knot[0]->Id;
            for(const auto* B:Knot)
            {
                Name=FMath::Min(Name,B->Id);
                Mouths.Add(B->Position*100.+FVector(0,0,160));
                bJoined=bJoined||FMaskyrSocialPresentation::Pair(*Own,*B);
            }
            Talk=-2-Name;Company=Knot.Num();Words=MaskyrTalk::Seed(Name,0,0);
            Chat.KnotSize=Company;Chat.HeardAt=Now;
        }
        else if(Chat.Piece<=-2&&Now-Chat.HeardAt<2.)
        {
            const int32 Name=-2-Chat.Piece;
            for(const auto& B:VerticalLatest->Bodies)
                if(B.Id==Name&&B.bVisible&&FVector::Dist(Own->Position,B.Position)<MaskyrTalk::Earshot+1.)
                {
                    Talk=Chat.Piece;Company=Chat.KnotSize;Words=MaskyrTalk::Seed(Name,0,0);
                    Mouths.Add(B.Position*100.+FVector(0,0,160));
                    bJoined=FMaskyrSocialPresentation::Pair(*Own,B);
                }
        }
    }
    if(Talk==-1){Chat.Piece=-1;Chat.Choice=Chat.Changes=0;return;}
    if(Chat.Piece!=Talk){Chat.Piece=Talk;Chat.Choice=Chat.Changes=0;}
    const bool bItalian=MaskyrLanguage::Italian();
    const auto Say=[bItalian](const MaskyrTalk::Text& T){return FString(UTF8_TO_TCHAR(bItalian?T.Italian:T.English));};
    const auto Quote=[](const FString& Said){return FString::Printf(TEXT("\u00AB%s\u00BB"),*Said);};
    if(!bJoined)Chat.Choice=Chat.Changes=0;
    if(Chat.Choice&&Now-Chat.ChosenAt>=MaskyrTalk::AnswerSeconds)Chat.Choice=0;
    Chat.bChoices=bJoined&&!Chat.Choice;
    if(Chat.bChoices&&bListening&&PC)
    {
        const int32 Pressed=PC->WasInputKeyJustPressed(EKeys::One)?1:PC->WasInputKeyJustPressed(EKeys::Two)?2:
            PC->WasInputKeyJustPressed(EKeys::Three)?3:0;
        if(Pressed==3)++Chat.Changes;
        else if(Pressed)
        {
            Chat.Choice=Pressed;Chat.ChosenAt=Now;Chat.bChoices=false;
            Chat.Subject=MaskyrTalk::TopicAt(Words,Moment,Chat.Changes);
        }
    }
    FString Voice;int32 Spoken=-1;
    if(Chat.Choice)
    {
        const auto& Topic=MaskyrTalk::Topics[Chat.Subject];
        const bool bAsking=Now-Chat.ChosenAt<MaskyrTalk::AskSeconds;
        Chat.bMine=bAsking;
        Chat.Line=bAsking?FString::Printf(TEXT("%s: %s"),bItalian?TEXT("Tu"):TEXT("You"),
                *Quote(Say(Chat.Choice==1?Topic.Question:Topic.Remark))):Quote(Say(Chat.Choice==1?Topic.Answer:Topic.Reply));
        if(!bAsking){Voice=UTF8_TO_TCHAR(Topic.Key);Spoken=Chat.Choice==1?6:7;}
    }
    else
    {
        const int32 Subject=MaskyrTalk::TopicAt(Words,Moment,Chat.Changes),Line=MaskyrTalk::LineAt(Words,Moment);
        // Alone with the player, someone only opens the subject and waits to be answered.
        if(Line>=0&&(Company>=2||(bJoined&&Line==0)))
        {
            const auto& Topic=MaskyrTalk::Topics[Subject];
            Chat.Line=Quote(Say(Topic.Lines[Line]));Voice=UTF8_TO_TCHAR(Topic.Key);Spoken=Line;
        }
    }
    if(IsValid(Audio)&&Spoken>=0&&!Voice.IsEmpty()&&Mouths.Num())
        Audio->PlayChat(FString::Printf(TEXT("voice_%s_chat_%s_%d"),bItalian?TEXT("it"):TEXT("en"),*Voice,Spoken),
            Mouths[Spoken%Mouths.Num()]);
    else if(IsValid(Audio))Audio->PlayChat(FString(),FVector::ZeroVector);
    // One's own figure speaks only one's own words.
    if(auto* Self=Visuals.Find(Own->Id))Self->bTalking=Chat.bMine;
}
