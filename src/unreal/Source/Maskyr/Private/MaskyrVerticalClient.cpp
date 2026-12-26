#include "MaskyrPracticeView.h"
#include "MaskyrPursuit.h"
#include "MaskyrDoorMotion.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInterface.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrSocialGesture.h"
#include "MaskyrStudyStage.h"
#include "MaskyrSpatialBounds.h"
#include "Camera/CameraComponent.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "HAL/PlatformMisc.h"
#include "Misc/App.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "InputCoreTypes.h"
#include "IWebSocket.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "MaskyrLanguage.h"
#include "DrawDebugHelpers.h"

namespace
{
    FString LocalV(const TCHAR* En,const TCHAR* It)
    {return MaskyrLanguage::Pick(En,It);}
    FString Look(int32 Id)
    {
        switch(Id)
        {
            case 0:return LocalV(TEXT("Noble"),TEXT("Nobile"));
            case 1:return LocalV(TEXT("Alchemist"),TEXT("Alchimista"));
            case 2:return LocalV(TEXT("Mercenary"),TEXT("Mercenario"));
            case 3:return LocalV(TEXT("Phantom"),TEXT("Fantasma"));
            case 4:return LocalV(TEXT("Merchant"),TEXT("Mercante"));
            case 5:return LocalV(TEXT("Scholar"),TEXT("Studioso"));
            case 6:return LocalV(TEXT("Artisan"),TEXT("Artigiano"));
            case 7:return LocalV(TEXT("Pilgrim"),TEXT("Pellegrino"));
            default:return TEXT("");
        }
    }
    FVector Center(const FMaskyrVerticalBody& B){return B.Position*100+FVector(0,0,100);}
}
bool AMaskyrPracticeView::FindClimb(const FVector& Feet,MaskyrPresentationMath::BodyMotion::RouteSample& Sample,FVector& Outward) const
{
    using namespace MaskyrPresentationMath::BodyMotion;
    Sample=RouteSample();
    const Vec At{Feet.X,Feet.Y,Feet.Z};
    for(const auto& L:VerticalLinks)
    {
        if(L.ClimbPath.Num()<2||L.ClimbPath.Num()>12||FMath::Abs(Feet.X-L.Entry.X)>6.||FMath::Abs(Feet.Y-L.Entry.Y)>6.)continue;
        Vec Path[12];
        for(int32 I=0;I<L.ClimbPath.Num();++I)Path[I]={L.ClimbPath[I].X,L.ClimbPath[I].Y,L.ClimbPath[I].Z};
        const RouteSample Found=LocateOnRoute(Path,L.ClimbPath.Num(),At);
        // A wall or an edge beats the run-up to a neighbouring climb; then the closest wins.
        // The view has a member called Stage, so the route stage needs its full name.
        const auto Rank=[](MaskyrPresentationMath::BodyMotion::Stage Where)
        {return Where==Stage::Wall?3:Where==Stage::TopOut?2:Where==Stage::Approach?1:0;};
        if(Rank(Found.Where)==0||Rank(Found.Where)<Rank(Sample.Where)||
           (Rank(Found.Where)==Rank(Sample.Where)&&Found.Distance>=Sample.Distance))continue;
        Sample=Found;
        Outward=L.Outward.IsNearlyZero()?FVector(Found.Rim.X-Found.Exit.X,Found.Rim.Y-Found.Exit.Y,0).GetSafeNormal():
            FVector(L.Outward.X,L.Outward.Y,0);
    }
    return Sample.Where!=Stage::None;
}

bool AMaskyrPracticeView::LoadVerticalLayout()
{
    // Every way out but the last one says in the log what was refused.
    struct FReport
    {
        const TCHAR* Part=TEXT("file");bool bRead=false;
        ~FReport(){if(!bRead)UE_LOG(LogTemp,Warning,TEXT("Maskyr map refused at %s"),Part);}
    } Report;
    FString Json;
    FString Path=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_VERTICAL_LAYOUT"));
    if(bNativeGame&&Path.IsEmpty())Path=FPaths::Combine(FPaths::ProjectContentDir(),TEXT("Maskyr/Training/district.json"));
    if(Path.IsEmpty()||!FFileHelper::LoadFileToString(Json,*Path)||Json.Len()>4194304)return false;
    Report.Part=TEXT("header");
    TSharedPtr<FJsonObject> Root;double Version=0;FString Map;
    const TArray<TSharedPtr<FJsonValue>>* Links=nullptr;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),Root)||!Root.IsValid()||
       !Root->TryGetNumberField(TEXT("version"),Version)||!Root->TryGetStringField(TEXT("map"),Map)||
       !((Version==2&&Map==TEXT("hollow-district-v2-study"))||(Version==3&&Map==TEXT("hollow-district-v3"))||
         (Version==4&&Map==TEXT("piazza-del-pavone-v1")))||
       !Root->TryGetArrayField(TEXT("links"),Links)||!Links||Links->Num()<1||Links->Num()>16384)return false;
    using MaskyrSpatialBounds::MaxX;using MaskyrSpatialBounds::MaxZ;using MaskyrSpatialBounds::MaxHeight;
    // The fountain's water and its birds stand where the map puts the basin.
    const TSharedPtr<FJsonObject>* Piazza=nullptr;
    PiazzaLife.Square({0,0},false);
    Report.Part=TEXT("fountain");
    if(Root->TryGetObjectField(TEXT("piazza"),Piazza)&&Piazza&&Piazza->IsValid())
    {
        const TArray<TSharedPtr<FJsonValue>>* Basin=nullptr;
        if(!(*Piazza)->TryGetArrayField(TEXT("fountain"),Basin)||!Basin||Basin->Num()!=2||
           !(*Basin)[0].IsValid()||!(*Basin)[1].IsValid()||
           (*Basin)[0]->Type!=EJson::Number||(*Basin)[1]->Type!=EJson::Number)return false;
        const double X=(*Basin)[0]->AsNumber(),Y=(*Basin)[1]->AsNumber();
        if(!FMath::IsFinite(X)||!FMath::IsFinite(Y)||FMath::Abs(X)>MaxX||FMath::Abs(Y)>MaxZ)return false;
        PiazzaLife.Square({X,Y},true);
    }
    // The piazza's windows are climbed through; elsewhere they are only opened and shut.
    bFacadeWindows=Piazza&&Piazza->IsValid();
    Report.Part=TEXT("doors");
    if(!ReadDoors(Piazza&&Piazza->IsValid()?*Piazza:nullptr))return false;
    KeeperPosts.Reset();
    ActivitySpots.Reset();
    Pulleys.Reset();
    Report.Part=TEXT("pulleys");
    const TArray<TSharedPtr<FJsonValue>>* Hoists=nullptr;
    if(Root->TryGetArrayField(TEXT("pulleys"),Hoists)&&Hoists)
    {
        if(Hoists->Num()>8)return false;
        for(const auto& Item:*Hoists)
        {
            double Id=0,X=0,Z=0,Height=0;
            const TArray<TSharedPtr<FJsonValue>>* Out=nullptr;
            if(!Item.IsValid()||Item->Type!=EJson::Object||
               !Item->AsObject()->TryGetNumberField(TEXT("id"),Id)||Id<1||Id>8||Id!=static_cast<int32>(Id)||
               !Item->AsObject()->TryGetNumberField(TEXT("x"),X)||!Item->AsObject()->TryGetNumberField(TEXT("z"),Z)||
               !Item->AsObject()->TryGetNumberField(TEXT("height"),Height)||
               !Item->AsObject()->TryGetArrayField(TEXT("outward"),Out)||!Out||Out->Num()!=2||
               !(*Out)[0].IsValid()||!(*Out)[1].IsValid()||
               (*Out)[0]->Type!=EJson::Number||(*Out)[1]->Type!=EJson::Number)return false;
            const FVector2D Toward((*Out)[0]->AsNumber(),(*Out)[1]->AsNumber());
            if(!FMath::IsFinite(X)||!FMath::IsFinite(Z)||!FMath::IsFinite(Height)||FMath::Abs(X)>MaxX||FMath::Abs(Z)>MaxZ||
               Height<=0||Height>MaxHeight||Toward.ContainsNaN()||FMath::Abs(Toward.SizeSquared()-1)>.01)return false;
            Pulleys.Add({static_cast<int32>(Id),FVector(X,Z,0),Toward,Height});
        }
    }
    ClimbHolds.Reset();
    Report.Part=TEXT("handholds");
    const TArray<TSharedPtr<FJsonValue>>* Holds=nullptr;
    if(Root->TryGetArrayField(TEXT("handholds"),Holds)&&Holds)
    {
        if(Holds->Num()>8192)return false;
        for(const auto& Item:*Holds)
        {
            double X=0,Y=0,Z=0;
            const TArray<TSharedPtr<FJsonValue>>* Normal=nullptr;
            if(!Item.IsValid()||Item->Type!=EJson::Object||
               !Item->AsObject()->TryGetNumberField(TEXT("x"),X)||
               !Item->AsObject()->TryGetNumberField(TEXT("z"),Y)||
               !Item->AsObject()->TryGetNumberField(TEXT("height"),Z)||
               !Item->AsObject()->TryGetArrayField(TEXT("normal"),Normal)||!Normal||Normal->Num()!=2||
               !(*Normal)[0].IsValid()||!(*Normal)[1].IsValid()||
               (*Normal)[0]->Type!=EJson::Number||(*Normal)[1]->Type!=EJson::Number)return false;
            const double NX=(*Normal)[0]->AsNumber(),NY=(*Normal)[1]->AsNumber(),Length=NX*NX+NY*NY;
            if(!FMath::IsFinite(X)||!FMath::IsFinite(Y)||!FMath::IsFinite(Z)||!FMath::IsFinite(Length)||
               FMath::Abs(X)>MaxX||FMath::Abs(Y)>MaxZ||Z< -2||Z>MaxHeight||Length<.9||Length>1.1)return false;
            const double Scale=1./FMath::Sqrt(Length);
            ClimbHolds.Add({{X,Y,Z},{NX*Scale,NY*Scale,0}});
        }
    }
    Ledges.Reset();
    Report.Part=TEXT("hangEdges");
    const TArray<TSharedPtr<FJsonValue>>* Edges=nullptr;
    if(Root->TryGetArrayField(TEXT("hangEdges"),Edges)&&Edges)
    {
        if(Edges->Num()>4096)return false;
        const auto Numbers=[](const TSharedPtr<FJsonObject>& O,const TCHAR* Name,int32 Count,double* Result)
        {
            const TArray<TSharedPtr<FJsonValue>>* Values=nullptr;
            if(!O->TryGetArrayField(Name,Values)||!Values||Values->Num()!=Count)return false;
            for(int32 I=0;I<Count;++I)
            {
                if(!(*Values)[I].IsValid()||(*Values)[I]->Type!=EJson::Number)return false;
                Result[I]=(*Values)[I]->AsNumber();if(!FMath::IsFinite(Result[I]))return false;
            }
            return true;
        };
        for(const auto& Item:*Edges)
        {
            double A[3],B[3],N[2];bool bWall=false,bHold=false;
            if(!Item.IsValid()||Item->Type!=EJson::Object||!Numbers(Item->AsObject(),TEXT("a"),3,A)||
               !Numbers(Item->AsObject(),TEXT("b"),3,B)||!Numbers(Item->AsObject(),TEXT("outward"),2,N)||
               !Item->AsObject()->TryGetBoolField(TEXT("wall"),bWall)||
               FMath::Abs(A[0])>MaxX||FMath::Abs(A[1])>MaxZ||A[2]< -2||A[2]>MaxHeight||
               FMath::Abs(B[0])>MaxX||FMath::Abs(B[1])>MaxZ||B[2]!=A[2]||
               FMath::Abs(FMath::Abs(N[0])+FMath::Abs(N[1])-1.)>.001)return false;
            Item->AsObject()->TryGetBoolField(TEXT("hold"),bHold);
            Ledges.Add({{A[0],A[1],A[2]},{B[0],B[1],B[2]},{N[0],N[1],0},bWall,bHold});
        }
    }
    Report.Part=TEXT("keepers");
    const TArray<TSharedPtr<FJsonValue>>* Keepers=nullptr;
    if(Root->TryGetArrayField(TEXT("keepers"),Keepers)&&Keepers)
    {
        if(Keepers->Num()>64)return false;
        for(const auto& Item:*Keepers)
        {
            double X=0,Z=0;
            if(!Item.IsValid()||Item->Type!=EJson::Object||!Item->AsObject()->TryGetNumberField(TEXT("x"),X)||
               !Item->AsObject()->TryGetNumberField(TEXT("z"),Z)||!FMath::IsFinite(X)||!FMath::IsFinite(Z)||
               FMath::Abs(X)>MaxX||FMath::Abs(Z)>MaxZ)return false;
            KeeperPosts.Add(FVector2D(X,Z));
        }
    }
    Report.Part=TEXT("activities");
    const TArray<TSharedPtr<FJsonValue>>* Spots=nullptr;
    if(Root->TryGetArrayField(TEXT("activities"),Spots)&&Spots)
    {
        if(Spots->Num()>8192)return false;
        for(const auto& Item:*Spots)
        {
            double X=0,Y=0,Z=0;FString Use;
            const TArray<TSharedPtr<FJsonValue>>* Face=nullptr;
            if(!Item.IsValid()||Item->Type!=EJson::Object||
               !Item->AsObject()->TryGetNumberField(TEXT("x"),X)||
               !Item->AsObject()->TryGetNumberField(TEXT("z"),Y)||
               !Item->AsObject()->TryGetNumberField(TEXT("height"),Z)||
               !Item->AsObject()->TryGetStringField(TEXT("kind"),Use)||
               !Item->AsObject()->TryGetArrayField(TEXT("face"),Face)||!Face||Face->Num()!=2||
               !(*Face)[0].IsValid()||!(*Face)[1].IsValid()||
               (*Face)[0]->Type!=EJson::Number||(*Face)[1]->Type!=EJson::Number)return false;
            const FVector2D Toward((*Face)[0]->AsNumber(),(*Face)[1]->AsNumber());
            const auto Kind=Use==TEXT("work")?MaskyrActivity::Kind::Work:Use==TEXT("browse")?MaskyrActivity::Kind::Browse:
                Use==TEXT("kneel")?MaskyrActivity::Kind::Kneel:Use==TEXT("drink")?MaskyrActivity::Kind::Drink:
                Use==TEXT("sit")?MaskyrActivity::Kind::Sit:Use==TEXT("sleep")?MaskyrActivity::Kind::Sleep:MaskyrActivity::Kind::None;
            if(Kind==MaskyrActivity::Kind::None||Toward.ContainsNaN()||!FMath::IsFinite(X)||!FMath::IsFinite(Y)||
               !FMath::IsFinite(Z)||FMath::Abs(X)>MaxX||FMath::Abs(Y)>MaxZ||Z< -2||Z>MaxHeight)return false;
            FActivitySpot Spot;Spot.Stand=FVector(X,Y,Z);Spot.Face=Toward;Spot.Use=Kind;
            if(Kind==MaskyrActivity::Kind::Sleep)
            {
                const auto Pair=[&Item](const TCHAR* Field,FVector2D& Into)
                {
                    const TArray<TSharedPtr<FJsonValue>>* Values=nullptr;
                    if(!Item->AsObject()->TryGetArrayField(Field,Values)||!Values||Values->Num()!=2||
                       !(*Values)[0].IsValid()||!(*Values)[1].IsValid()||
                       (*Values)[0]->Type!=EJson::Number||(*Values)[1]->Type!=EJson::Number)return false;
                    Into=FVector2D((*Values)[0]->AsNumber(),(*Values)[1]->AsNumber());
                    return !Into.ContainsNaN();
                };
                if(!Pair(TEXT("lie"),Spot.Lie)||!Pair(TEXT("head"),Spot.Head))return false;
            }
            ActivitySpots.Add(Spot);
        }
    }
    BuildSeats();
    Report.Part=TEXT("links");
    TSet<int32> Ids;
    for(const auto& Item:*Links)
    {
        if(!Item.IsValid()||Item->Type!=EJson::Object)return false;
        const auto O=Item->AsObject();double Id=0;
        const TArray<TSharedPtr<FJsonValue>>* Entry=nullptr;const TArray<TSharedPtr<FJsonValue>>* Exit=nullptr;FString Kind;
        if(!O->TryGetNumberField(TEXT("id"),Id)||Id<1||Id>65535||Id!=static_cast<int32>(Id)||Ids.Contains(static_cast<int32>(Id))||
           !O->TryGetStringField(TEXT("kind"),Kind)||!(Kind==TEXT("door")||Kind==TEXT("climb")||Kind==TEXT("jump")||
           Kind==TEXT("hatch")||Kind==TEXT("drop"))||!O->TryGetArrayField(TEXT("entry"),Entry)||!Entry||Entry->Num()!=3||
           !O->TryGetArrayField(TEXT("exit"),Exit)||!Exit||Exit->Num()!=3)return false;
        double N[3],End[3];
        for(int32 I=0;I<3;++I)
        {
            if(!(*Entry)[I].IsValid()||(*Entry)[I]->Type!=EJson::Number||
               !(*Exit)[I].IsValid()||(*Exit)[I]->Type!=EJson::Number)return false;
            N[I]=(*Entry)[I]->AsNumber();if(!FMath::IsFinite(N[I]))return false;
            End[I]=(*Exit)[I]->AsNumber();if(!FMath::IsFinite(End[I]))return false;
        }
        if(FMath::Abs(N[0])>MaxX||FMath::Abs(N[1])>MaxZ||N[2]<-2||N[2]>MaxHeight||
           FMath::Abs(End[0])>MaxX||FMath::Abs(End[1])>MaxZ||End[2]<-2||End[2]>MaxHeight)return false;
        const bool bClimb=Kind==TEXT("climb")&&End[2]>N[2];
        Ids.Add(static_cast<int32>(Id));
        const bool bDrop=Kind==TEXT("drop");
        // A long, shallow, wall-less link is an interior stair: bodies walk it instead of playing the climb clip.
        const bool bStairs=(bClimb||bDrop)&&FMath::Abs(End[2]-N[2])>=2.0&&FVector2D::Distance(FVector2D(N[0],N[1]),FVector2D(End[0],End[1]))>=3.0;
        FVector2D Outward=FVector2D::ZeroVector;
        const TArray<TSharedPtr<FJsonValue>>* Out=nullptr;
        if(O->TryGetArrayField(TEXT("outward"),Out)&&Out&&Out->Num()==2&&(*Out)[0].IsValid()&&(*Out)[1].IsValid())
        {
            const FVector2D Candidate((*Out)[0]->AsNumber(),(*Out)[1]->AsNumber());
            if(!Candidate.ContainsNaN()&&Candidate.SizeSquared()>.9&&Candidate.SizeSquared()<1.1)Outward=Candidate;
        }
        bool bWalkway=false;O->TryGetBoolField(TEXT("walkway"),bWalkway);
        VerticalLinks.Add({static_cast<int32>(Id),FVector(N[0],N[1],N[2]),bClimb?.85f:bDrop?1.1f:.4f,bClimb,bDrop,FVector(End[0],End[1],End[2]),Outward,bStairs&&Outward.IsNearlyZero(),Kind==TEXT("door"),bWalkway});
        const bool bStairLink=bStairs&&Outward.IsNearlyZero();
        if(Kind==TEXT("jump")||bStairLink||bClimb)
        {
            const TArray<TSharedPtr<FJsonValue>>* PathPoints=nullptr;
            if(!O->TryGetArrayField(TEXT("path"),PathPoints)||!PathPoints||PathPoints->Num()<2||PathPoints->Num()>12)return false;
            for(const auto& Point:*PathPoints)
            {
                if(!Point.IsValid()||Point->Type!=EJson::Array)return false;
                const auto& Values=Point->AsArray();
                if(Values.Num()!=3)return false;
                double V[3];
                for(int32 I=0;I<3;++I)
                {
                    if(!Values[I].IsValid()||Values[I]->Type!=EJson::Number)return false;
                    V[I]=Values[I]->AsNumber();if(!FMath::IsFinite(V[I]))return false;
                }
                if(FMath::Abs(V[0])>MaxX||FMath::Abs(V[1])>MaxZ||V[2]<-2||V[2]>MaxHeight)return false;
                auto& LinkPath=Kind==TEXT("jump")?VerticalLinks.Last().JumpPath:
                    bStairLink?VerticalLinks.Last().StairPath:VerticalLinks.Last().ClimbPath;
                LinkPath.Add(FVector(V[0],V[1],V[2]));
            }
        }
    }
    for(auto& Window:WindowVisuals)
        if(auto* Leaf=Window.Leaf.Get())
        {
            TArray<USceneComponent*> Pieces;Leaf->GetChildrenComponents(true,Pieces);
            for(auto* Piece:Pieces)Piece->DestroyComponent();
            Leaf->DestroyComponent();
        }
    WindowVisuals.Reset();
    const TArray<TSharedPtr<FJsonValue>>* Windows=nullptr;
    Report.Part=TEXT("windows");
    if(Root->TryGetArrayField(TEXT("windows"),Windows)&&Windows&&!Windows->IsEmpty())
    {
        if(Windows->Num()>256)return false;
        auto* Cube=LoadObject<UStaticMesh>(nullptr,TEXT("/Engine/BasicShapes/Cube.Cube"));
        auto* Glass=FixtureMaterial(TEXT("WindowGlass"),TEXT("Glass"),FLinearColor(.045f,.06f,.055f),.1f,0.f);
        auto* Timber=FixtureMaterial(TEXT("Timber"),TEXT("Walnut"),FLinearColor(.13f,.068f,.032f),.8f,0.f);
        if(!Cube||!Glass||!Timber)return false;
        // The district's casement glows with daylight from the room; the piazza's is plain glass both ways.
        auto* Daylight=bFacadeWindows?nullptr:
            LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/MI_Dress_WindowDaylight.MI_Dress_WindowDaylight"));
        if(!Daylight)Daylight=Glass;
        TSet<int32> WindowIds;
        for(const auto& Item:*Windows)
        {
            if(!Item.IsValid()||Item->Type!=EJson::Object)return false;
            const auto O=Item->AsObject();
            double Id=0,X=0,Z=0,Floor=0;
            const TArray<TSharedPtr<FJsonValue>>* Normal=nullptr;
            if(!O->TryGetNumberField(TEXT("id"),Id)||Id<1||Id>256||Id!=static_cast<int32>(Id)||WindowIds.Contains(static_cast<int32>(Id))||
               !O->TryGetNumberField(TEXT("x"),X)||!O->TryGetNumberField(TEXT("z"),Z)||!O->TryGetNumberField(TEXT("floor"),Floor)||
               !FMath::IsFinite(X)||!FMath::IsFinite(Z)||!FMath::IsFinite(Floor)||FMath::Abs(X)>MaxX||FMath::Abs(Z)>MaxZ||Floor<0||Floor>MaxHeight||
               !O->TryGetArrayField(TEXT("normal"),Normal)||!Normal||Normal->Num()!=2||
               !(*Normal)[0].IsValid()||!(*Normal)[1].IsValid())return false;
            const double NX=(*Normal)[0]->AsNumber(),NY=(*Normal)[1]->AsNumber();
            if(!((FMath::Abs(NX)==1&&NY==0)||(FMath::Abs(NY)==1&&NX==0)))return false;
            WindowIds.Add(static_cast<int32>(Id));
            auto* Leaf=NewObject<USceneComponent>(this);
            if(!Leaf)return false;
            AddInstanceComponent(Leaf);
            Leaf->SetMobility(EComponentMobility::Movable);
            Leaf->RegisterComponent();
            // Centimetres around the leaf centre; local +Y faces the room while the window is closed.
            const auto AddPiece=[this,Cube,Leaf](const FVector& At,const FVector& Size,UMaterialInterface* Material)
            {
                auto* Piece=NewObject<UStaticMeshComponent>(this);
                AddInstanceComponent(Piece);
                Piece->SetMobility(EComponentMobility::Movable);
                Piece->SetStaticMesh(Cube);Piece->SetMaterial(0,Material);
                Piece->SetCollisionEnabled(ECollisionEnabled::NoCollision);
                Piece->SetupAttachment(Leaf);
                Piece->RegisterComponent();
                Piece->SetRelativeLocation(At);Piece->SetRelativeScale3D(Size/100.);
            };
            AddPiece(FVector(0,-1.5,0),FVector(142,2,202),Glass);
            AddPiece(FVector(0,1.5,0),FVector(142,2,202),Daylight);
            for(const double Side:{-71.,71.})AddPiece(FVector(Side,0,0),FVector(8,9,210),Timber);
            for(const double Rail:{-101.,101.})AddPiece(FVector(0,0,Rail),FVector(142,9,8),Timber);
            AddPiece(FVector::ZeroVector,FVector(5,9,202),Timber);
            for(const double Bar:{-34.,34.})AddPiece(FVector(0,0,Bar),FVector(142,9,4),Timber);
            FWindowVisual Visual;Visual.Id=static_cast<int32>(Id);
            Visual.Origin=FVector(X*100,Z*100,Floor*100);
            Visual.Normal=FVector(NX,NY,0);Visual.Leaf=Leaf;
            O->TryGetBoolField(TEXT("night"),Visual.bNight);
            WindowVisuals.Add(Visual);
        }
        UpdateWindowVisuals(0);
    }
    BuildPalaceDoors();
    Report.bRead=true;
    return true;
}

void AMaskyrPracticeView::UpdateWindowVisuals(float DeltaSeconds)
{
    for(auto& W:WindowVisuals)
    {
        auto* Leaf=W.Leaf.Get();if(!Leaf)continue;
        const bool Open=VerticalLatest.IsSet()&&VerticalLatest->OpenWindows.Contains(W.Id);
        const float Opening=FMath::FInterpConstantTo(W.Opening,Open?1.f:0.f,DeltaSeconds,3.5f);
        // Most windows stand still: only a moving leaf is put somewhere else.
        if(W.bPlaced&&Opening==W.Opening)continue;
        W.Opening=Opening;W.bPlaced=true;
        const FVector Tangent(-W.Normal.Y,W.Normal.X,0);
        // A facade's casement hangs inside the wall, where a shut one stops bodies.
        const FVector Hinge=W.Origin+W.Normal*(bFacadeWindows?-20.:3.)-Tangent*75.+FVector(0,0,185);
        const FQuat Swing(FVector::UpVector,FMath::DegreesToRadians(-100.f*W.Opening));
        const FVector Direction=Swing.RotateVector(Tangent);
        Leaf->SetWorldLocationAndRotation(Hinge+Direction*75.,Direction.Rotation().Quaternion());
    }
}

bool AMaskyrPracticeView::ReadDoors(const TSharedPtr<FJsonObject>& Piazza)
{
    for(auto& Visual:DoorVisuals)
        for(auto& Piece:Visual.Pieces)
            if(auto* Component=Piece.Get()){RemoveInstanceComponent(Component);Component->DestroyComponent();}
    DoorVisuals.Reset();EveningTick=MAX_int32;
    double Shutting=0;
    if(Piazza.IsValid()&&Piazza->TryGetNumberField(TEXT("eveningTick"),Shutting))
    {
        if(!(Shutting>0&&Shutting<=14400)||Shutting!=int32(Shutting))return false;
        EveningTick=int32(Shutting);
    }
    const TArray<TSharedPtr<FJsonValue>>* Doors=nullptr;
    if(!Piazza.IsValid()||!Piazza->TryGetArrayField(TEXT("doors"),Doors)||!Doors)return true;
    if(Doors->Num()>64)return false;
    for(const auto& Item:*Doors)
    {
        double Id=0,X=0,Z=0,Floor=0,Width=0,Height=0,Depth=0;FString Kind;bool bNight=false;
        const TArray<TSharedPtr<FJsonValue>>* Normal=nullptr;
        if(!Item.IsValid()||Item->Type!=EJson::Object)return false;
        const auto O=Item->AsObject();
        if(!O->TryGetNumberField(TEXT("id"),Id)||Id!=DoorVisuals.Num()+1||!O->TryGetStringField(TEXT("kind"),Kind)||
           !(Kind==TEXT("house")||Kind==TEXT("shop")||Kind==TEXT("guarded")||Kind==TEXT("home")||Kind==TEXT("hatch")||Kind==TEXT("balcony"))||
           !O->TryGetNumberField(TEXT("x"),X)||!O->TryGetNumberField(TEXT("z"),Z)||!O->TryGetNumberField(TEXT("floor"),Floor)||
           !O->TryGetNumberField(TEXT("width"),Width)||!O->TryGetNumberField(TEXT("height"),Height)||
           !O->TryGetNumberField(TEXT("depth"),Depth)||
           !O->TryGetBoolField(TEXT("night"),bNight)||!O->TryGetArrayField(TEXT("normal"),Normal)||!Normal||Normal->Num()!=2||
           !(*Normal)[0].IsValid()||!(*Normal)[1].IsValid())return false;
        const double NX=(*Normal)[0]->AsNumber(),NY=(*Normal)[1]->AsNumber();
        if(!FMath::IsFinite(X)||!FMath::IsFinite(Z)||!FMath::IsFinite(Floor)||
           FMath::Abs(X)>MaskyrSpatialBounds::MaxX||FMath::Abs(Z)>MaskyrSpatialBounds::MaxZ||
           !(Floor>=0&&Floor<=MaskyrSpatialBounds::MaxHeight)||
           !(Width>=.5&&Width<=8)||!(Height>=.1&&Height<=4)||!(Depth>=.1&&Depth<=8)||
           !((FMath::Abs(NX)==1&&NY==0)||(FMath::Abs(NY)==1&&NX==0)))return false;
        FDoorVisual Visual;
        auto& D=Visual.Door;
        D.Id=static_cast<int32>(Id);D.X=float(X);D.Y=float(Z);D.Floor=float(Floor);D.Width=float(Width);D.Height=float(Height);
        D.NX=float(NX);D.NY=float(NY);
        // A home's front door and its balcony's have a single leaf.
        D.Home=Kind==TEXT("home")||Kind==TEXT("balcony");D.StandsOpen=Kind==TEXT("shop")||Kind==TEXT("guarded");D.Night=bNight;
        D.Guarded=Kind==TEXT("guarded");
        D.Hatch=Kind==TEXT("hatch");D.Depth=float(Depth);
        Visual.Opening=D.StandsOpen?1.f:0.f;
        DoorVisuals.Add(MoveTemp(Visual));
    }
    BuildDoors();
    return true;
}

// A fixture the match moves, such as a casement or a door leaf, takes the material the current map
// has for it: the district's, the piazza's, or else a plain one that is always there.
UMaterialInterface* AMaskyrPracticeView::FixtureMaterial(const TCHAR* District,const TCHAR* Piazza,const FLinearColor& Plain,float Roughness,float Metallic)
{
    const FString Path=bFacadeWindows?
        FString::Printf(TEXT("/Game/Generated/Piazza/MI_Pavone_%s_1.MI_Pavone_%s_1"),Piazza,Piazza):
        FString::Printf(TEXT("/Game/Generated/Materials/MI_Dress_%s.MI_Dress_%s"),District,District);
    if(auto* Found=LoadObject<UMaterialInterface>(nullptr,*Path,nullptr,LOAD_NoWarn|LOAD_Quiet))return Found;
    auto* Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy"));
    if(!Base)return nullptr;
    auto* Painted=UMaterialInstanceDynamic::Create(Base,this);
    Painted->SetVectorParameterValue(TEXT("Color"),Plain);
    Painted->SetScalarParameterValue(TEXT("Roughness"),Roughness);
    Painted->SetScalarParameterValue(TEXT("Metallic"),Metallic);
    return Painted;
}

// Each leaf is a walnut board with three iron straps and a ring on either face.
void AMaskyrPracticeView::BuildDoors()
{
    UStaticMesh* Cube=LoadObject<UStaticMesh>(nullptr,TEXT("/Engine/BasicShapes/Cube.Cube"));
    if(!Cube)return;
    UMaterialInterface* Wood=FixtureMaterial(TEXT("Walnut"),TEXT("Walnut"),FLinearColor(.13f,.068f,.032f),.8f,0.f);
    UMaterialInterface* Iron=FixtureMaterial(TEXT("Iron"),TEXT("Iron"),FLinearColor(.045f,.045f,.05f),.4f,.85f);
    for(auto& Visual:DoorVisuals)
    {
        const int32 Leaves=Visual.Door.Home?1:2;
        for(int32 Index=0;Index<Leaves*6;++Index)
        {
            auto* Piece=NewObject<UStaticMeshComponent>(this);
            AddInstanceComponent(Piece);
            Piece->SetMobility(EComponentMobility::Movable);
            Piece->SetStaticMesh(Cube);
            Piece->SetCollisionEnabled(ECollisionEnabled::NoCollision);
            if(auto* Material=Index%6==0?Wood:Iron)Piece->SetMaterial(0,Material);
            Piece->RegisterComponent();
            Visual.Pieces.Add(Piece);
        }
        Visual.bPlaced=false;
    }
    UpdateDoors(0.f);
}

void AMaskyrPracticeView::UpdateDoors(float DeltaSeconds)
{
    for(auto& Visual:DoorVisuals)
    {
        const auto& D=Visual.Door;
        const bool Open=VerticalLatest.IsSet()?VerticalLatest->OpenDoors.Contains(D.Id):D.StandsOpen;
        // A swing takes about four tenths of a second.
        const float Next=MaskyrDoorMotion::Advance(Visual.Opening,Open,DeltaSeconds*.6f);
        if(Visual.bPlaced&&Next==Visual.Opening)continue;
        Visual.Opening=Next;Visual.bPlaced=true;
        for(int32 Leaf=0;Leaf<Visual.Pieces.Num()/6;++Leaf)
        {
            if(D.Hatch){PlaceLid(Visual,Leaf);continue;}
            const auto Pose=MaskyrDoorMotion::Leaf(D,D.Home||Leaf==1?1:-1,Visual.Opening);
            const FQuat Rotation=FRotator(0,FMath::RadiansToDegrees(FMath::Atan2(Pose.DirY,Pose.DirX)),0).Quaternion();
            const FVector Hinge=FVector(Pose.HingeX,Pose.HingeY,D.Floor)*100.;
            const double Length=Pose.Length*100.,Height=D.Height*100.-4.;
            const auto Place=[&](int32 Index,const FVector& Local,const FVector& Size)
            {
                if(auto* Piece=Visual.Pieces[Leaf*6+Index].Get())
                {
                    Piece->SetWorldLocationAndRotation(Hinge+Rotation.RotateVector(Local),Rotation);
                    Piece->SetWorldScale3D(Size*.01);
                }
            };
            Place(0,FVector(Length*.5,0,Height*.5),FVector(Length-1,8,Height));
            int32 Index=1;
            for(const double At:{.14,.5,.86})Place(Index++,FVector(Length*.5,0,Height*At),FVector(Length-10,10,8));
            for(const double Face:{-6.5,6.5})Place(Index++,FVector(Length-16,Face,112),FVector(11,4,14));
        }
    }
}

// Half a trapdoor: planks across the opening, straps and a ring.
void AMaskyrPracticeView::PlaceLid(const FDoorVisual& Visual,int32 Leaf)
{
    const auto& D=Visual.Door;
    const auto Pose=MaskyrDoorMotion::Lid(D,Leaf?1:-1,Visual.Opening);
    const FVector Along(-D.NY,D.NX,0),Out(Pose.DirX,Pose.DirY,Pose.DirZ);
    const FQuat Rotation=FRotationMatrix::MakeFromXY(Along,Out).ToQuat();
    FVector Hinge=FVector(Pose.HingeX,Pose.HingeY,Pose.HingeZ)*100.;
    const double Length=Pose.Length*100.,Width=D.Width*100.-2.;
    // Local x runs along the hinge, y out over the opening and z up off the planks.
    const double Up=Leaf?1.:-1.;
    const auto Place=[&](int32 Index,const FVector& Local,const FVector& Size)
    {
        if(auto* Piece=Visual.Pieces[Leaf*6+Index].Get())
        {
            Piece->SetWorldLocationAndRotation(Hinge+Rotation.RotateVector(FVector(Local.X,Local.Y,Local.Z*Up)),Rotation);
            Piece->SetWorldScale3D(Size*.01);
        }
    };
    Place(0,FVector(0,Length*.5,-4),FVector(Width,Length-1,8));
    int32 Index=1;
    for(const double At:{-.38,0.,.38})Place(Index++,FVector(Width*At,Length*.5,1),FVector(10,Length-8,3));
    for(const double At:{-18.,18.})Place(Index++,FVector(At,Length-14,3),FVector(14,11,4));
}

bool AMaskyrPracticeView::DoorInTheWay(const FVector& From,const FVector& To) const
{
    const float A[3]{float(From.X),float(From.Y),float(From.Z)},B[3]{float(To.X),float(To.Y),float(To.Z)};
    return DoorVisuals.ContainsByPredicate([&](const FDoorVisual& V)
    {
        const bool Open=VerticalLatest.IsSet()?VerticalLatest->OpenDoors.Contains(V.Door.Id):V.Door.StandsOpen;
        return !Open&&MaskyrDoorMotion::Blocks(V.Door,A,B);
    });
}

// The palace leaves are presentation only. Traversal and access remain server-owned.
void AMaskyrPracticeView::BuildPalaceDoors()
{
    for(auto& Door:PalaceDoors)
        for(auto& Piece:Door.Pieces)
            if(auto* Component=Piece.Get()){RemoveInstanceComponent(Component);Component->DestroyComponent();}
    PalaceDoors.Reset();
    UStaticMesh* Cube=LoadObject<UStaticMesh>(nullptr,TEXT("/Engine/BasicShapes/Cube.Cube"));
    if(!Cube)return;
    UMaterialInterface* Wood=FixtureMaterial(TEXT("Timber"),TEXT("Walnut"),FLinearColor(.13f,.068f,.032f),.8f,0.f);
    UMaterialInterface* Iron=FixtureMaterial(TEXT("Iron"),TEXT("Iron"),FLinearColor(.045f,.045f,.05f),.4f,.85f);
    for(const auto& Link:VerticalLinks)
    {
        // Only the two exterior palace portals, once per reverse link pair.
        if(!Link.bDoor||(Link.Id!=101&&Link.Id!=201))continue;
        const FVector Center=(Link.Entry+Link.Exit)*50.;
        for(int32 Side:{-1,1})
        {
            FPalaceDoorLeaf Door;
            Door.Side=Side;
            Door.Hinge=Center+FVector(Side*120.,0,0);
            for(int32 Index=0;Index<7;++Index)
            {
                auto* Piece=NewObject<UStaticMeshComponent>(this);
                AddInstanceComponent(Piece);
                Piece->SetMobility(EComponentMobility::Movable);
                Piece->SetStaticMesh(Cube);
                Piece->SetCollisionEnabled(ECollisionEnabled::NoCollision);
                if(Index==0||Index==1||Index==2||Index==3||Index==4)
                {if(Wood)Piece->SetMaterial(0,Wood);}
                else if(Iron)Piece->SetMaterial(0,Iron);
                Piece->RegisterComponent();
                Door.Pieces.Add(Piece);
            }
            PalaceDoors.Add(MoveTemp(Door));
        }
    }
    UpdatePalaceDoors(0.f);
}

void AMaskyrPracticeView::UpdatePalaceDoors(float DeltaSeconds)
{
    for(auto& Door:PalaceDoors)
    {
        const FVector Center=Door.Hinge-FVector(Door.Side*120.,0,0);
        bool Open=false;
        if(VerticalLatest.IsSet())
            for(const auto& Body:VerticalLatest->Bodies)
            {
                if(!Body.bVisible)continue;
                const FVector Feet=Body.Position*100.;
                if(FMath::Abs(Feet.Z-Center.Z)>220.)continue;
                const float Distance=static_cast<float>(FVector2D::Distance(FVector2D(Feet.X,Feet.Y),FVector2D(Center.X,Center.Y))*.01);
                if(MaskyrDoorMotion::WantsOpen(Distance,Door.Opening)){Open=true;break;}
            }
        const float Next=MaskyrDoorMotion::Advance(Door.Opening,Open,DeltaSeconds);
        if(Door.bPlaced&&Next==Door.Opening)continue;
        Door.Opening=Next;
        Door.bPlaced=true;
        const float Yaw=Door.Side<0?90.f*Door.Opening:180.f-90.f*Door.Opening;
        const FQuat Rotation=FRotator(0,Yaw,0).Quaternion();
        const auto Place=[&](int32 Index,const FVector& Local,const FVector& Size)
        {
            if(auto* Piece=Door.Pieces[Index].Get())
            {
                Piece->SetWorldLocationAndRotation(Door.Hinge+Rotation.RotateVector(Local),Rotation);
                Piece->SetWorldScale3D(Size*.01);
            }
        };
        Place(0,FVector(58,0,120),FVector(116,8,240));
        for(int32 Face=0;Face<2;++Face)
        {
            const float Sign=Face==0?-1.f:1.f;
            Place(1+Face*2,FVector(58,Sign*5,62),FVector(86,3,80));
            Place(2+Face*2,FVector(58,Sign*5,176),FVector(86,3,92));
            Place(5+Face,FVector(103,Sign*9,115),FVector(12,9,12));
        }
    }
}
void AMaskyrPracticeView::OnVerticalMessage(const FString& Message)
{
    // A change is read against the frame received before it, whether or not that one has been shown.
    const FMaskyrVerticalObservation* Previously=VerticalArriving.Num()?&VerticalArriving.Last().Value:
        VerticalLatest.IsSet()?&VerticalLatest.GetValue():nullptr;
    FMaskyrVerticalObservation Frame;
    if(!FMaskyrVerticalWire::Decode(Message,Mode,Previously,HighestSent,Frame,bSocialCatalog?8:4))
    {UE_LOG(LogTemp,Warning,TEXT("Maskyr vertical frame rejected (highest sent %d, previous tick %d)"),
        HighestSent,Previously?Previously->Tick:-1);
        Fail();Status=LocalV(TEXT("Training data rejected. Check client and service versions."),TEXT("Dati del test rifiutati. Controlla le versioni del client e del servizio."));return;}
    LastReceive=FPlatformTime::Seconds();
    const double Due=VerticalPacer.Arrived(Frame.Tick,LastReceive);
    VerticalArriving.Emplace(Due,MoveTemp(Frame));
    ShowDueFrames(LastReceive);
}
void AMaskyrPracticeView::ShowDueFrames(double Now)
{
    // A backlog is worked off at once; what is shown never falls far behind.
    while(!bFailed&&VerticalArriving.Num()&&(VerticalArriving[0].Key<=Now||VerticalArriving.Num()>6))
    {
        FMaskyrVerticalObservation Frame=MoveTemp(VerticalArriving[0].Value);
        VerticalArriving.RemoveAt(0);
        ShowVerticalFrame(MoveTemp(Frame));
    }
    if(bFailed)VerticalArriving.Reset();
}
void AMaskyrPracticeView::ShowVerticalFrame(FMaskyrVerticalObservation&& Frame)
{
    const double Shown=FPlatformTime::Seconds();
    if(Frame.State==TEXT("running")||Frame.State==TEXT("finished"))ScorePulse.Observe(Frame.Score,Shown);
    if(Frame.State==TEXT("running"))TargetNotice.Observe(Frame.TargetAppearance,Shown);
    if(IsValid(Audio)&&Frame.State==TEXT("running")&&VerticalLatest.IsSet()&&VerticalLatest->State==TEXT("running"))
    {
        if(Frame.bAlive&&Frame.IncomingUntil>Frame.Tick&&Frame.IncomingUntil!=VerticalLatest->IncomingUntil)Audio->PlayOwnCue(0);
        if(Frame.Score!=VerticalLatest->Score)Audio->PlayOwnCue(Frame.Score>VerticalLatest->Score?1:2);
    }
    IncomingCue.Observe(Frame.Tick,Frame.IncomingUntil,Frame.State==TEXT("running")&&Frame.bAlive);
    if(Frame.State==TEXT("aborted"))
    {
        Visuals.Empty();Freeze();bTerminal=true;NearbyLink=NearbyClimbLink=NearbyDropLink=0;VerticalAction=TEXT("none");
        Status=LocalV(TEXT("Match aborted"),TEXT("Partita interrotta"));
    }
    else if(Frame.State==TEXT("waiting"))Status=bRoomMatch?LocalV(TEXT("Waiting for your friends"),TEXT("In attesa dei tuoi amici")):
        LocalV(TEXT("Waiting for four players"),TEXT("In attesa di quattro giocatori"));
    else
    {
        const int32 Gap=VerticalLatest.IsSet()?Frame.Tick-VerticalLatest->Tick:0;
        for(const auto& B:Frame.Bodies)
        {
            const bool New=!Visuals.Contains(B.Id);
            auto& V=Visuals.FindOrAdd(B.Id);
            const auto* Previous=VerticalLatest.IsSet()?VerticalLatest->Bodies.FindByPredicate([&B](const FMaskyrVerticalBody& P){return P.Id==B.Id;}):nullptr;
            if(Frame.State==TEXT("running")&&B.bVisible&&B.bWindup&&Previous&&Previous->bVisible&&!Previous->bWindup)
                V.bSwingPending=true;
            if(!B.bVisible)V.bSwingPending=false;
            const FVector Target=Center(B);const FQuat Rotation=FMaskyrSkeletalPose::FacingRotation(B.Facing);
            if(Frame.State==TEXT("running")&&!New&&V.bVisible&&!B.bVisible)
            {
                // The body was struck out of the scene: let it fall where it stood and shake the view by distance.
                const double Moment=FPlatformTime::Seconds();
                V.GhostUntil=Moment+1.9;V.ImpactAt=Moment;
                const float Distance=FVector::Dist(GetActorLocation(),V.Position);
                CameraShake.Trigger(Moment,B.Id==Frame.OwnId?12.f:FMath::Clamp(9.f*(1.f-Distance/1400.f),0.f,9.f));
                using namespace MaskyrPresentationMath::BodyMotion;
                const FVector Stood=V.Position*.01;
                V.bFallAway=Frame.Bodies.ContainsByPredicate([this,&B,&Stood](const FMaskyrVerticalBody& Other)
                {
                    const auto* Attacker=Visuals.Find(Other.Id);
                    if(Other.Id==B.Id||!Other.bVisible||!Attacker||(!Other.bWindup&&Attacker->Strike.Start<0))return false;
                    const FVector At=Attacker->Position*.01;
                    return FVector::DistSquared(At,Stood)<=1.44&&
                        RearTakedown({At.X,At.Y,At.Z},{Stood.X,Stood.Y,Stood.Z},{B.Facing.X,B.Facing.Y,0});
                });
            }
            bool Snap=New||!Previous||Gap<1||Gap>6||V.bVisible!=B.bVisible||FVector::DistSquared(V.Position,Target)>22500||Frame.State!=TEXT("running");
            V.Start=Snap?Target:V.Position;V.Target=Target;V.Position=V.Start;
            V.TargetRotation=Rotation;
            if(Snap){V.Rotation=Rotation;V.BodyHeading.Reset(Rotation.Rotator().Yaw);V.YawRate=0.;V.TorsoLean=FQuat::Identity;}
            V.Elapsed=0;V.Duration=Snap?0:MaskyrPresentationMath::BlendDuration(Gap);V.bVisible=B.bVisible;V.Appearance=B.Appearance;V.Speed=B.Speed;
            // Door links share the traversing state with climbs. Match the
            // public position to a level doorway for cosmetic grounded gait.
            const bool WasDoor=V.bDoorWalk,WasJump=V.bRouteJump,WasStair=V.bStairWalk;
            V.bDoorWalk=false;V.bRouteJump=false;V.bStairWalk=false;
            if(!Snap&&B.bVisible&&B.Motion==TEXT("traversing")&&Previous)
            {
                const FVector Delta=B.Position-Previous->Position;
                const bool Holding=Delta.SizeSquared()<1e-8&&Previous->Motion==TEXT("traversing");
                const auto Matches=[&B,&Delta,Holding](const FVector& A,const FVector& E,bool bDoor,bool WasMatched)
                {
                    return MaskyrPresentationMath::TraversalSegmentMatches(
                        B.Position.X,B.Position.Y,B.Position.Z,A.X,A.Y,A.Z,E.X,E.Y,E.Z,
                        Delta.X,Delta.Y,Delta.Z,Holding,WasMatched,bDoor);
                };
                for(const auto& L:VerticalLinks)
                {
                    if(L.bDoor&&FMath::Abs(B.Position.Z-L.Entry.Z)<=.20&&Matches(L.Entry,L.Exit,true,WasDoor))
                        V.bDoorWalk=true;
                    for(int32 I=1;I<L.JumpPath.Num();++I)
                        if(Matches(L.JumpPath[I-1],L.JumpPath[I],false,WasJump)){V.bRouteJump=true;break;}
                    for(int32 I=1;I<L.StairPath.Num();++I)
                        if(Matches(L.StairPath[I-1],L.StairPath[I],false,WasStair)){V.bStairWalk=true;break;}
                }
            }
            if(V.bRouteJump){V.bDoorWalk=false;V.bStairWalk=false;}
            V.MotionAge=0;
            V.MotionSampleSpeed=Snap?0:MaskyrPresentationMath::HorizontalSampleSpeed(
                B.Position.X-Previous->Position.X,B.Position.Y-Previous->Position.Y,Gap/30.f);
            V.bConversing=Frame.State==TEXT("running")&&Frame.Bodies.ContainsByPredicate([&B](const FMaskyrVerticalBody& Other){return FMaskyrSocialPresentation::Pair(B,Other);});
            V.bWorking=Frame.State==TEXT("running")&&FMaskyrSocialPresentation::Eligible(B)&&B.Speed<=.18f&&
                KeeperPosts.ContainsByPredicate([&B](const FVector2D& Post){return FVector2D::Distance(Post,FVector2D(B.Position.X,B.Position.Y))<=.45f;});
            auto Use=MaskyrActivity::Kind::None;
            if(Frame.State==TEXT("running")&&FMaskyrSocialPresentation::Eligible(B))
                for(const auto& Spot:ActivitySpots)
                    if(Spot.Use!=MaskyrActivity::Kind::Sit&&Spot.Use!=MaskyrActivity::Kind::Sleep&&
                        MaskyrActivity::AtSpot(B.Position.X-Spot.Stand.X,B.Position.Y-Spot.Stand.Y,B.Position.Z-Spot.Stand.Z,
                        B.Facing.X,B.Facing.Y,Spot.Face.X,Spot.Face.Y,B.Speed)){Use=Spot.Use;break;}
            V.Seat=Frame.State==TEXT("running")&&FMaskyrSocialPresentation::Eligible(B)?SeatOf(B):-1;
            V.Bed=Frame.State==TEXT("running")&&FMaskyrSocialPresentation::Eligible(B)&&V.Seat<0?BedOf(B):-1;
            if(V.Bed>=0)V.LastBed=V.Bed;
            if(V.Seat>=0)Use=MaskyrActivity::Kind::Sit;
            else if(V.Bed>=0)Use=MaskyrActivity::Kind::Sleep;
            if(V.Activity!=Use){V.Activity=Use;V.ActivitySince=Shown;}
            if(Snap){V.WallFacing.Reset();V.WallShift=FVector::ZeroVector;for(float& Weight:V.LimbWeights)Weight=0;V.RenderedSpeed=0;V.Gait.Reset(B.Id);V.SeatBlend=0;V.LieBlend=0;V.SocialBlend=0;V.GestureBlend=0;V.HeadYaw=0;V.Cadence.Reset();V.Push.Reset();V.NextTalk=0;}
            if(New||Gap>6)V.Strike.Reset();
            else if(Previous&&Previous->Motion==TEXT("airborne")&&Previous->bWindup&&B.bWindup&&B.Motion==TEXT("grounded"))
                V.Strike.Land(Frame.Tick);
            V.Strike.Observe(Frame.Tick,B.bWindup,Frame.State==TEXT("running")&&B.bVisible&&!B.bStaggered&&
                B.Motion==TEXT("grounded")&&(B.bWindup||B.Speed<=.25f));
            if(Snap)V.WallMove=MaskyrPresentationMath::BodyMotion::Travel::None;
        }
        FrameGap=FMath::Clamp(Gap,1,6);
        for(const auto& M:Frame.Moves)
            if(auto* V=Visuals.Find(M.Id))
            {
                const int32 Began=Frame.Tick-M.Tick;
                if(V->WallMove!=MaskyrPresentationMath::BodyMotion::Travel::None&&V->MoveStart==Began&&V->MoveTo==M.To)continue;
                V->WallMove=MaskyrPresentationMath::BodyMotion::TravelFor(TCHAR_TO_ANSI(*M.Kind));
                V->MoveFrom=M.From;V->MoveTo=M.To;V->MoveStart=Began;V->MoveTicks=M.Ticks;V->MoveReaches=-2;
            }
        bTerminal=Frame.State==TEXT("finished");
        Status=FString::Printf(TEXT("%s %d:%02d | %s %d"),*(bRoomMatch?LocalV(TEXT("With friends"),TEXT("Con amici")):
            bSoloTraining?LocalV(TEXT("Solo training"),TEXT("Allenamento in solitaria")):LocalV(TEXT("Vertical study"),TEXT("Studio verticale"))),
            Frame.RemainingMs/60000,(Frame.RemainingMs/1000)%60,*LocalV(TEXT("Score"),TEXT("Punti")),Frame.Score);
        if(Frame.Mode==TEXT("manhunt"))Status+=Frame.bHunter?LocalV(TEXT(" | Hunter"),TEXT(" | Cacciatore")):LocalV(TEXT(" | Runner"),TEXT(" | Fuggitivo"));
        if(Frame.TargetAppearance>=0)Status+=FString::Printf(TEXT(" | %s %s"),*LocalV(TEXT("Target appearance"),TEXT("Aspetto bersaglio")),*Look(Frame.TargetAppearance));
        if(bTerminal){Freeze();NearbyLink=NearbyClimbLink=NearbyDropLink=0;VerticalAction=TEXT("none");Status=bSoloTraining?FString::Printf(TEXT("%s | %s %d"),*LocalV(TEXT("Training complete"),TEXT("Allenamento terminato")),*LocalV(TEXT("Score"),TEXT("Punti")),Frame.Score):LocalV(TEXT("Study completed"),TEXT("Studio terminato"));}
    }
    VerticalLatest=MoveTemp(Frame);
    if(IsValid(Audio)&&VerticalLatest->State==TEXT("running"))
        if(const auto* Own=VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==VerticalLatest->OwnId;}))
            Audio->PlayCity(VerticalLatest->City,VerticalLatest->CitySince,VerticalLatest->CityLine,VerticalLatest->Tick,Own->Position*100.,
                FVector(VerticalLatest->CityAt.X*100.,VerticalLatest->CityAt.Y*100.,0),MaskyrLanguage::Italian());
    if(bNativeGame&&VerticalLatest->State==TEXT("finished"))RequestTrainingResult();
}
// The ledge a body with its feet here hangs from, whichever way the wall looks, or -1.
int32 AMaskyrPracticeView::LedgeHeldAt(const FVector& Feet,const FVector2D& Facing) const
{
    namespace Move=MaskyrPresentationMath::BodyMotion;
    const Move::Vec Spot{Feet.X,Feet.Y,Feet.Z};
    int32 Best=-1;double Least=.6;
    for(const double Turn:{1.,-1.})
    {
        const int32 Found=Move::FindLedge(Ledges.GetData(),Ledges.Num(),Spot,{Facing.X*Turn,Facing.Y*Turn,0},-1);
        Move::LedgeSample Sample;
        if(Found<0||!Move::Measure(Ledges[Found],Spot,Sample))continue;
        const double Off=FMath::Abs(Sample.Below-Move::HangDrop)+FMath::Abs(Sample.Out-Move::HangOut);
        if(Off<Least){Least=Off;Best=Found;}
    }
    return Best;
}

// The hoists are drawn from the layout; rider and counterweight follow public positions only.
void AMaskyrPracticeView::RenderPulleys(double Now)
{
    for(const auto& Pulley:Pulleys)
    {
        // Frame of the rope: X toward the street, Y along the wall, .2 m from the foot toward the wall.
        const FVector Inward(-Pulley.Outward.X,-Pulley.Outward.Y,0);
        const FTransform Frame(FRotator(0,FMath::RadiansToDegrees(FMath::Atan2(Pulley.Outward.Y,Pulley.Outward.X)),0),
            (Pulley.Foot+Inward*.2)*100.);
        const double Top=Pulley.Top*100.,Wheel=Top+215.,WallX=-(MaskyrPursuit::PulleyWall-.2)*100.;
        const auto Piece=[&](EMaskyrStudyShape Shape,EMaskyrStudyTone Tone,const FVector& At,const FVector& SizeCm,const FRotator& Turn)
        {
            FMaskyrStudyPart Part;Part.Shape=Shape;Part.Tone=Tone;
            Part.Transform=FTransform(Turn,At,SizeCm/100.)*Frame;
            Stage->AddPart(Part);
        };
        const auto Box=[&](EMaskyrStudyTone Tone,const FVector& At,const FVector& SizeCm)
        {Piece(EMaskyrStudyShape::Box,Tone,At,SizeCm,FRotator::ZeroRotator);};
        const auto Rope=[&](double Y,double From,double To)
        {
            if(To>From)Piece(EMaskyrStudyShape::Cylinder,EMaskyrStudyTone::Linen,FVector(0,Y,(From+To)*.5),
                FVector(3.5,3.5,To-From),FRotator::ZeroRotator);
        };
        // A post on the eaves, a long jib over the street with its brace, and a wheel for each rope.
        const double Post=WallX-20.,Reach=10.-Post;
        Box(EMaskyrStudyTone::Wood,FVector(Post,0,Top+117),FVector(16,16,235));
        Box(EMaskyrStudyTone::Wood,FVector(Post+Reach*.5,0,Top+232),FVector(Reach+16,16,16));
        Box(EMaskyrStudyTone::Wood,FVector(0,22,Top+232),FVector(10,58,10));
        const double Run=Reach*.6,Rise=150.;
        Piece(EMaskyrStudyShape::Box,EMaskyrStudyTone::Wood,FVector(Post+Run*.5,0,Top+227-Rise*.5),
            FVector(FMath::Sqrt(Run*Run+Rise*Rise),9,9),FRotator(FMath::RadiansToDegrees(FMath::Atan2(Rise,Run)),0,0));
        for(const double Y:{0.,45.})
            Piece(EMaskyrStudyShape::Cylinder,EMaskyrStudyTone::Metal,FVector(0,Y,Wheel),FVector(30,30,7),FRotator(0,0,90));
        const bool bRidden=Pulley.RiderHeight>=0;
        const double Stirrup=bRidden?Pulley.RiderHeight*100.+10.:25.;
        Rope(0,FMath::Min(Stirrup,Wheel),Wheel);
        Piece(EMaskyrStudyShape::Cylinder,EMaskyrStudyTone::Metal,FVector(0,0,Stirrup),FVector(18,18,5),FRotator::ZeroRotator);
        // The wedge at the foot that a kick knocks free.
        Box(EMaskyrStudyTone::Wood,FVector(-20,0,9),FVector(22,26,18));
        const double Weight=MaskyrPursuit::CounterweightHeight(Pulley.Top,Pulley.RiderHeight,Now-Pulley.RiddenAt)*100.;
        Box(EMaskyrStudyTone::Stone,FVector(0,45,Weight),FVector(32,32,42));
        Box(EMaskyrStudyTone::Metal,FVector(0,45,Weight+24),FVector(10,10,8));
        Rope(45,Weight+28,Wheel);
    }
}
// Draws every loose object from the latest public frame and a shard burst the moment one breaks.
void AMaskyrPracticeView::RenderLoose(double Now)
{
    bLooseNearby=bCarryingLoose=false;
    if(!VerticalLatest.IsSet()||!Stage)return;
    if(VerticalLatest->Tick<2)LooseVisuals.Reset();
    const auto* Own=VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==VerticalLatest->OwnId;});
    for(const auto& M:VerticalLatest->Movables)
    {
        EMaskyrMovableKind Kind;
        if(!FMaskyrMovableModel::KindFromName(M.Kind,Kind))continue;
        auto& L=LooseVisuals.FindOrAdd(M.Id);
        const FVector Cm=M.Position*100.;
        const double Yaw=(M.Id*47)%360;
        if(M.State==TEXT("broken"))
        {
            if(L.State!=TEXT("broken")){L.BrokeAt=Now;L.State=M.State;}
            TArray<FMaskyrStudyPart> Shards;
            FMaskyrMovableModel::Debris(Kind,Now-L.BrokeAt,L.LastCm,M.Id,Shards);
            for(const auto& P:Shards)Stage->AddPart(P);
            continue;
        }
        if(M.State==TEXT("flying")&&L.State!=TEXT("flying"))L.FlightStart=Now;
        L.State=M.State;
        const float Half=FMaskyrMovableModel::HeightCm(Kind)*.5f;
        TArray<FMaskyrStudyPart> Parts;
        if(M.State==TEXT("resting"))
        {
            FMaskyrMovableModel::Build(Kind,FTransform(FRotator(0,Yaw,0),Cm),Parts);
            L.LastCm=Cm;
        }
        else
        {
            // Carried and thrown objects are centred on their reported position and tumble in flight.
            double HolderYaw=Yaw;
            FVector Centre=Cm;
            if(const auto* V=M.Holder?Visuals.Find(M.Holder):nullptr)
            {
                HolderYaw=V->Rotation.Rotator().Yaw;
                // A carried one is drawn where the holder's hands are, a little nearer than the rules keep it.
                if(M.State==TEXT("carried")&&V->bVisible)
                {
                    using namespace MaskyrPresentationMath::BodyMotion;
                    const FVector Feet=(V->Position-FVector(0,0,100))*.01,Toward=V->Rotation.RotateVector(FVector(0,1,0));
                    const Vec Load=CarriedAt({Feet.X,Feet.Y,Feet.Z},{Toward.X,Toward.Y,0},FMaskyrMovableModel::HalfWide(Kind));
                    Centre=FVector(Load.X,Load.Y,Load.Z)*100.;
                }
            }
            const FQuat Spin=M.State==TEXT("flying")?FMaskyrMovableModel::Tumble(Now-L.FlightStart,M.Id):FQuat::Identity;
            FMaskyrMovableModel::Build(Kind,FTransform::Identity,Parts);
            for(auto& P:Parts)P.Transform=P.Transform*FTransform(FVector(0,0,-Half))*FTransform(Spin*FQuat(FRotator(0,HolderYaw,0)),Centre);
            L.LastCm=FVector(Centre.X,Centre.Y,FMath::Max(0.,Centre.Z-Half));
        }
        for(const auto& P:Parts)Stage->AddPart(P);
        if(Own&&Own->Id==M.Holder)bCarryingLoose=true;
        else if(M.Id<10000&&Own&&M.State==TEXT("resting")&&FMath::Abs(M.Position.Z-Own->Position.Z)<.8&&
            FVector2D::Distance(FVector2D(M.Position.X,M.Position.Y),FVector2D(Own->Position.X,Own->Position.Y))<=1.5)bLooseNearby=true;
    }
}
void AMaskyrPracticeView::VerticalTick(float Dt,double Now)
{
    ShowDueFrames(Now);
    if(!IsValid(Stage))return;
    UpdatePalaceDoors(Dt);
    UpdateDoors(Dt);
    UpdateWindowVisuals(Dt);
    auto* PC=GetWorld()->GetFirstPlayerController();
    const bool Focused=PC&&FApp::HasFocus();
    const bool Running=!bFailed&&!bTerminal&&bConnected&&VerticalLatest.IsSet()&&VerticalLatest->State==TEXT("running");
    const auto* Own=VerticalLatest.IsSet()?VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==VerticalLatest->OwnId;}):nullptr;
    NearbyLink=NearbyClimbLink=NearbyDropLink=0;SocialCandidate=0;bStrikeHint=false;
    EdgeHintState=0;bDropStrikeHint=false;
    NearbyWindow=0;bNearbyWindowOpen=false;bNearbyWindowLocked=false;bWindowHang=false;
    NearbyDoor=0;bNearbyDoorOpen=bNearbyHatch=bNearGuard=false;
    NearbyPulley=0;bLockInSight=false;
    UpdateChat(Own,Now,PC,Focused&&!Controls.bMenu);
    if(Focused)
    {
        Controls.Adjust(int32(PC->IsInputKeyDown(EKeys::Right))-int32(PC->IsInputKeyDown(EKeys::Left)),
            int32(PC->IsInputKeyDown(EKeys::X))-int32(PC->IsInputKeyDown(EKeys::Z)),FMath::Clamp(static_cast<double>(Dt),0.0,.25));
        if(PC->WasInputKeyJustPressed(EKeys::Tab))Controls.bMenu=!Controls.bMenu;
        // Right mouse button or Left Alt: look around while the run direction stays as it was.
        Controls.UpdateFreeLook(bNativeGame&&(PC->IsInputKeyDown(EKeys::RightMouseButton)||PC->IsInputKeyDown(EKeys::LeftAlt)),Dt);
        if(bNativeGame&&!Controls.bMenu)
        {
            if(PC->WasInputKeyJustPressed(EKeys::MiddleMouseButton)){Controls.SwapShoulder();CameraShoulder.Reset();}
            float MouseX=0,MouseY=0;PC->GetInputMouseDelta(MouseX,MouseY);
            Controls.MouseOrbit(MouseX*Options.MouseScale(),-MouseY*Options.MouseScale());
            if(PC->WasInputKeyJustPressed(EKeys::MouseScrollUp))Controls.Adjust(0,-1,.18);
            if(PC->WasInputKeyJustPressed(EKeys::MouseScrollDown))Controls.Adjust(0,1,.18);
        }
    }
    if(!Focused)Controls.UpdateFreeLook(false,Dt);
    Controls.UpdateShoulder(Dt);
    if(Running&&Own&&Own->bVisible&&!Controls.bMenu)
    {
        namespace Move=MaskyrPresentationMath::BodyMotion;
        // People far across the square, or well above and below, can be marked.
        auto Reachable=[&](const FMaskyrVerticalBody& B)
        {
            const double Above=Own->Position.Z-B.Position.Z;
            return B.Id!=Own->Id&&B.bVisible&&FVector::Dist(Own->Position,B.Position)<=MaskyrPursuit::LockKeep&&
                Above>=-12&&Above<=14.5;
        };
        auto Line=[&](const FMaskyrVerticalBody& B)
        {
            if(!Reachable(B))return false;
            // Eye to head at a distance, over heads and stalls; chest to chest at arm's length.
            const bool Far=FVector::Dist(Own->Position,B.Position)>2.4;
            const FVector From=Center(*Own)+FVector(0,0,Far||Own->Position.Z-B.Position.Z>.75?70:0),To=Center(B)+FVector(0,0,Far?60:0);
            return !DoorInTheWay(From*.01,To*.01)&&!GetWorld()->LineTraceTestByChannel(From,To,ECC_Visibility);
        };
        const auto* Locked=VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==LockedId;});
        bLockInSight=Locked&&Line(*Locked);
        if(bLockInSight)LockSeenAt=Now;
        if(!Locked||!Reachable(*Locked)||Now-LockSeenAt>MaskyrPursuit::LockGrace)LockedId=0;
        if(Focused&&PC->WasInputKeyJustPressed(EKeys::Q))
        {
            if(LockedId)LockedId=0;
            else
            {
                TArray<FMaskyrLockCandidate> Candidates;
                for(const auto& B:VerticalLatest->Bodies)
                    if(Line(B))Candidates.Add({B.Id,FVector2D(B.Position.X,B.Position.Y),true});
                LockedId=FMaskyrViewControls::ChooseLock(Own->Id,FVector2D(Own->Position.X,Own->Position.Y),Controls.Yaw,Candidates,
                    MaskyrPursuit::LockReach,MaskyrPursuit::LockKeep);
                if(LockedId){bLockInSight=true;LockSeenAt=Now;}
            }
        }
        const auto* StrikeBody=VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==LockedId;});
        if(StrikeBody&&Line(*StrikeBody)&&Own->Motion==TEXT("grounded")&&VerticalLatest->bAlive&&VerticalLatest->StunnedUntil<=VerticalLatest->Tick)
        {
            const FVector Delta=StrikeBody->Position-Own->Position;
            const FVector2D Direction=FVector2D(Delta.X,Delta.Y).GetSafeNormal();
            bStrikeHint=Delta.Size()<=1.95&&FVector2D::DotProduct(Direction,Own->Facing)>=.65;
        }
        const Move::Vec OwnFeet{Own->Position.X,Own->Position.Y,Own->Position.Z},OwnFacing{Own->Facing.X,Own->Facing.Y,0};
        if(!bStrikeHint&&VerticalLatest->bAlive&&VerticalLatest->StunnedUntil<=VerticalLatest->Tick&&
           (VerticalLatest->Mode!=TEXT("manhunt")||VerticalLatest->bHunter)&&
           (Own->Motion==TEXT("grounded")||Own->Motion==TEXT("hanging")||Own->Motion==TEXT("airborne")))
        {
            // Hands on an edge the body faces the wall, so it drops onto what lies behind.
            const Move::Vec Ahead=Own->Motion==TEXT("hanging")?Move::Scale(OwnFacing,-1):OwnFacing;
            for(const auto& B:VerticalLatest->Bodies)
                if((!LockedId||B.Id==LockedId)&&B.Motion==TEXT("grounded")&&
                    Move::DropTarget(OwnFeet,Ahead,{B.Position.X,B.Position.Y,B.Position.Z},LockedId!=0)&&Line(B))
                {bDropStrikeHint=true;DropStrikeId=B.Id;break;}
        }
        if(Own->Motion==TEXT("grounded")&&VerticalLatest->bAlive&&VerticalLatest->StunnedUntil<=VerticalLatest->Tick)
        {
            TArray<FMaskyrLockCandidate> Nearby;
            for(const auto& B:VerticalLatest->Bodies)
                if(B.Motion==TEXT("grounded")&&!B.bStaggered&&!B.bWindup&&FVector::Dist(Own->Position,B.Position)<=2.4&&
                    FMath::Abs(Own->Position.Z-B.Position.Z)<=.75&&Line(B))
                    Nearby.Add({B.Id,FVector2D(B.Position.X,B.Position.Y),true});
            SocialCandidate=FMaskyrViewControls::ChooseSocial(Own->Id,FVector2D(Own->Position.X,Own->Position.Y),Controls.Yaw,LockedId,Nearby);
        }
        if(Own->Motion==TEXT("traversing"))
            for(const auto& W:WindowVisuals)
            {
                const FVector P=Own->Position*100.-W.Origin;
                const double Out=FVector::DotProduct(P,W.Normal);
                const double Side=FVector::DotProduct(P,FVector(-W.Normal.Y,W.Normal.X,0));
                if(Out>30&&Out<120&&FMath::Abs(Side)<70&&P.Z> -100&&P.Z< -45)bWindowHang=true;
            }
        // A facade's window is also worked while hanging below its sill.
        if(bFacadeWindows&&Own->Motion==TEXT("hanging"))
            for(const auto& W:WindowVisuals)
            {
                const FVector P=Own->Position*100.-W.Origin;
                const double Out=FVector::DotProduct(P,W.Normal);
                const double Side=FVector::DotProduct(P,FVector(-W.Normal.Y,W.Normal.X,0));
                if(Out<30||Out>70||FMath::Abs(Side)>90||P.Z<-150||P.Z>-110)continue;
                NearbyWindow=W.Id;bNearbyWindowOpen=VerticalLatest->OpenWindows.Contains(W.Id);bWindowHang=true;
                bNearbyWindowLocked=!bNearbyWindowOpen&&W.bNight&&VerticalLatest->Tick>=EveningTick;
                break;
            }
        if(Own->Motion==TEXT("grounded"))
        {
            double Best=220.;
            for(const auto& W:WindowVisuals)
            {
                const FVector Delta=W.Origin-Own->Position*100.;
                const double Distance=FVector2D(Delta.X,Delta.Y).Size();
                if(FMath::Abs(Delta.Z)>50||Distance<1||Distance>Best)continue;
                // From the room only, close enough to reach.
                if(bFacadeWindows)
                {
                    const double Out=-FVector::DotProduct(Delta,W.Normal);
                    if(Out>-40||Out<-150||FMath::Abs(FVector::DotProduct(Delta,FVector(-W.Normal.Y,W.Normal.X,0)))>90)continue;
                }
                const FVector2D Direction=FVector2D(Delta.X,Delta.Y)/Distance;
                if(FVector2D::DotProduct(Direction,Own->Facing)<.55)continue;
                Best=Distance;NearbyWindow=W.Id;bNearbyWindowOpen=VerticalLatest->OpenWindows.Contains(W.Id);
            }
        }
        for(const auto& V:DoorVisuals)
            bNearGuard|=V.Door.Guarded&&FMath::Abs(float(Own->Position.Z)-V.Door.Floor)<.5f&&
                MaskyrDoorMotion::Outward(V.Door,float(Own->Position.X),float(Own->Position.Y))>0.f&&
                FVector2D::Distance(FVector2D(Own->Position.X,Own->Position.Y),FVector2D(V.Door.X,V.Door.Y))<4.5;
        // A hatch is also worked from the stair below it.
        if(Own->Motion==TEXT("grounded")||Own->Motion==TEXT("traversing"))
        {
            float Best=1.6f;
            for(const auto& V:DoorVisuals)
            {
                const bool bShutForNight=V.Door.Night&&VerticalLatest->Tick>=EveningTick;
                if((V.Door.StandsOpen&&!bShutForNight)||(!V.Door.Hatch&&Own->Motion!=TEXT("grounded")))continue;
                const float Px=float(Own->Position.X),Py=float(Own->Position.Y);
                // A door before one comes first, a hatch only when there is none.
                const float Away=V.Door.Hatch?1.6f:FMath::Abs(MaskyrDoorMotion::Outward(V.Door,Px,Py));
                if(Away>Best||(V.Door.Hatch&&NearbyDoor>0)||!MaskyrDoorMotion::AtHand(V.Door,Px,Py,float(Own->Position.Z),
                    float(Own->Facing.X),float(Own->Facing.Y)))continue;
                Best=Away;NearbyDoor=V.Door.Id;bNearbyHatch=V.Door.Hatch;bNearbyDoorOpen=VerticalLatest->OpenDoors.Contains(V.Door.Id);
            }
        }
        if(Own->Motion==TEXT("grounded"))
            for(const auto& Pulley:Pulleys)
                if(FVector::Dist(Own->Position,Pulley.Foot)<=1.2)
                {NearbyPulley=Pulley.Id;break;}
        double Nearest=TNumericLimits<double>::Max(),NearestClimb=TNumericLimits<double>::Max(),NearestDrop=TNumericLimits<double>::Max();
        if(Own->Motion==TEXT("grounded"))
            for(const auto& L:VerticalLinks)
            {
                // Interior stairs, level doorways and bridges are driven by ordinary movement on the server.
                if(L.bStairs||L.bWalkway)continue;
                const double D=FVector::Dist(Own->Position,L.Entry);
                if(D>L.Radius)continue;
                if(D<Nearest){Nearest=D;NearbyLink=L.Id;}
                if(L.bClimb&&D<NearestClimb){NearestClimb=D;NearbyClimbLink=L.Id;}
                if(L.bDrop&&D<NearestDrop){NearestDrop=D;NearbyDropLink=L.Id;}
            }
        if(Own->Motion==TEXT("hanging"))EdgeHintState=1;
        else if(Own->Motion==TEXT("grounded")&&!NearbyDropLink&&Ledges.ContainsByPredicate(
            [&](const Move::Ledge& Edge){return Move::AtRim(Edge,OwnFeet,OwnFacing);}))EdgeHintState=2;
        UpdatePrompts(*Own,Now);
        if(Focused&&VerticalLatest->bAlive&&VerticalLatest->StunnedUntil<=VerticalLatest->Tick)
        {
            // A key shown on the thing looked at names it to the server, which walks the body there.
            const auto Use=[this](MaskyrFocus::Press Key)
            {
                for(int32 I=0;I<FocusCount;++I)
                    if(FocusRows[I].Key==Key&&FocusRows[I].Send!=MaskyrFocus::Use::None)
                    {
                        VerticalAction=TEXT("use");VerticalActionTarget=Looked.Id;VerticalActionLink=static_cast<int32>(FocusRows[I].Send);
                        return true;
                    }
                return false;
            };
            // A leap or a climb shares the jump key: running, or pushing away from it, still just jumps.
            const auto Leaping=[this,PC]
            {
                if(PC->IsInputKeyDown(EKeys::LeftShift)||PC->IsInputKeyDown(EKeys::RightShift))return false;
                const FVector2D Push=Controls.Axes(int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S)),
                    int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A)),true,true);
                const auto* Self=VerticalLatest->Bodies.FindByPredicate([this](const FMaskyrVerticalBody& B){return B.Id==VerticalLatest->OwnId;});
                const FVector2D Toward=Self?FVector2D(Looked.Anchor.X-Self->Position.X,Looked.Anchor.Y-Self->Position.Y).GetSafeNormal():FVector2D::ZeroVector;
                return Push.IsNearlyZero()||FVector2D::DotProduct(Push.GetSafeNormal(),Toward)>.5;
            };
            if(PC->WasInputKeyJustPressed(EKeys::F)){VerticalAction=TEXT("parry");VerticalActionTarget=VerticalActionLink=0;}
            else if(VerticalAction==TEXT("none"))
            {
                if(PC->WasInputKeyJustPressed(EKeys::E)){VerticalAction=TEXT("strike");VerticalActionTarget=LockedId;}
                else if(PC->WasInputKeyJustPressed(EKeys::G)){VerticalAction=TEXT("social");VerticalActionTarget=VerticalLatest->bSocial?0:SocialCandidate;}
                else if(PC->WasInputKeyJustPressed(EKeys::X)&&Use(MaskyrFocus::Press::Take)){}
                else if(PC->WasInputKeyJustPressed(EKeys::V)&&Use(MaskyrFocus::Press::Pass)){}
                else if(Looked.What==MaskyrFocus::Kind::Window&&PC->WasInputKeyJustPressed(EKeys::LeftMouseButton)&&Use(MaskyrFocus::Press::Take)){}
                else if(!NearbyDropLink&&PC->WasInputKeyJustPressed(EKeys::C)&&Use(MaskyrFocus::Press::Hang)){}
                else if(PC->WasInputKeyJustPressed(EKeys::SpaceBar)&&Leaping()&&Use(MaskyrFocus::Press::Jump)){}
                else if((NearbyDoor>0||(bFacadeWindows&&NearbyWindow>0))&&PC->WasInputKeyJustPressed(EKeys::V)){VerticalAction=TEXT("pass");VerticalActionTarget=VerticalActionLink=0;}
                else if((PC->WasInputKeyJustPressed(EKeys::X)&&(bLooseNearby||bCarryingLoose||VerticalLatest->HouseholdHint==1||NearbyWindow>0||NearbyPulley>0||NearbyDoor>0||SeatState>0))||
                        (NearbyWindow>0&&PC->WasInputKeyJustPressed(EKeys::LeftMouseButton)))
                    {VerticalAction=TEXT("interact");VerticalActionTarget=VerticalActionLink=0;}
                else if(Own->Motion==TEXT("traversing")&&PC->WasInputKeyJustPressed(EKeys::C)){VerticalAction=TEXT("release");VerticalActionTarget=VerticalActionLink=0;}
                else if(PC->WasInputKeyJustPressed(EKeys::SpaceBar))
                {
                    // The server selects a directional grab or an ordinary jump.
                    // Explicit traversal remains available on R.
                    VerticalAction=TEXT("jump");
                }
                else if(NearbyDropLink&&PC->WasInputKeyJustPressed(EKeys::C)){VerticalAction=TEXT("traverse");VerticalActionLink=NearbyDropLink;}
                // Elsewhere on a rim the same key climbs down to hang, and lets go once hanging.
                else if((Own->Motion==TEXT("grounded")||Own->Motion==TEXT("hanging"))&&PC->WasInputKeyJustPressed(EKeys::C))
                    {VerticalAction=TEXT("release");VerticalActionTarget=VerticalActionLink=0;}
                else if(NearbyLink&&PC->WasInputKeyJustPressed(EKeys::R)){VerticalAction=TEXT("traverse");VerticalActionLink=NearbyLink;}
            }
        }
    }
    else{LockedId=0;VerticalAction=TEXT("none");ClearPrompts();}
    bool bTraversalActionNearby=true;
    if(VerticalAction==TEXT("traverse"))
    {
        bTraversalActionNearby=false;
        if(Own)for(const auto& L:VerticalLinks)
            if(L.Id==VerticalActionLink&&FVector::Dist(Own->Position,L.Entry)<=L.Radius){bTraversalActionNearby=true;break;}
    }
    if(!Focused||Controls.bMenu||!bTraversalActionNearby||(VerticalAction==TEXT("strike")&&VerticalActionTarget!=0&&LockedId!=VerticalActionTarget)||(VerticalAction==TEXT("social")&&VerticalActionTarget!=0&&SocialCandidate!=VerticalActionTarget))VerticalAction=TEXT("none");
    FVector Origin=GetActorLocation();
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        const FVector Before=V.Position;
        V.Elapsed=FMath::Min(V.Duration,V.Elapsed+FMath::Max(0.f,Dt));
        const float T=V.Duration>0?V.Elapsed/V.Duration:1;
        V.Position=FMath::Lerp(V.Start,V.Target,T);
        if(FMath::IsFinite(Dt)&&Dt>0)V.MotionAge+=Dt;
        V.RenderedSpeed=MaskyrPresentationMath::SnapshotSpeedAtAge(V.MotionSampleSpeed,V.MotionAge,V.Duration);
        V.FallSpeed=FMath::Lerp(V.FallSpeed,static_cast<float>(Dt>.0001f?(V.Position.Z-Before.Z)/Dt:0.),static_cast<float>(MaskyrPresentationMath::DampingAlpha(12.,Dt)));
        const FVector2D Travel(V.Target.X-V.Start.X,V.Target.Y-V.Start.Y);
        const FQuat Desired=V.RenderedSpeed>.08f&&Travel.SizeSquared()>.000001
            ?FMaskyrSkeletalPose::FacingRotation(Travel):V.TargetRotation;
        const double Heading=V.BodyHeading.Step(Desired.Rotator().Yaw,V.RenderedSpeed,Dt);
        V.Rotation=FRotator(0.,Heading,0.).Quaternion();
        V.YawRate=FMath::Lerp(V.YawRate,static_cast<float>(V.BodyHeading.Rate),
            static_cast<float>(MaskyrPresentationMath::DampingAlpha(10.,Dt)));
    }
    if(Own)
        if(const auto* V=Visuals.Find(Own->Id))
        {
            Origin=V->Position;
            const bool Snap=!bCameraOriginReady||FVector::DistSquared(Origin,PreviousCameraOrigin)>22500;
            const FVector Follow=CameraFollow.Update(Origin,Dt,Snap);
            const FVector Pivot=Origin+FVector(0,0,45);
            const FVector Focus=Follow+FVector(0,0,45);
            FVector LockAim=FVector::ZeroVector;bool bLocked=false;
            if(const auto* L=Visuals.Find(LockedId);L&&L->bVisible)
            {
                if(bLockInSight)LockSeenPosition=L->Position;
                Controls.AssistYaw(Origin,LockSeenPosition,Dt);Controls.AssistPitch(Origin,LockSeenPosition,Dt);
                LockAim=Controls.LockFocus(Pivot,LockSeenPosition);bLocked=true;
            }
            const float StrikePhase=Running?V->Strike.Sample(VerticalLatest->Tick+FMath::Min(1.f,V->Elapsed*30.f)):-1.f;
            const float Confirmed=FMaskyrPresentation::EliminationPhase(VerticalLatest->Tick,VerticalLatest->ProtectedUntil,FMath::Min(1.f,V->Elapsed*30.f));
            const float Cinematic=FMath::Max(FMaskyrPresentation::StrikeCameraPulse(StrikePhase),
                FMaskyrPresentation::StrikeCameraPulse(Confirmed));
            const FVector Shake=CameraShake.Offset(Now);
            const auto AimFor=[&](double Scale){return bLocked?LockAim:Controls.ShoulderFocus(Focus,Scale);};
            const auto DesiredFor=[&](double Scale)
            {
                const FVector Aim=AimFor(Scale);
                const FVector Natural=Controls.ShoulderPosition(Controls.Camera(Follow),Scale);
                FVector Desired=FMath::Lerp(Natural,Aim,.13f*Cinematic);
                Desired+=(Aim-Desired).Rotation().RotateVector(Shake);
                return Desired;
            };
            const auto ClearFor=[&](const FVector& Desired)
            {
                FHitResult Hit;
                const double Length=FVector::Dist(Pivot,Desired);
                if(GetWorld()->SweepSingleByChannel(Hit,Pivot,Desired,FQuat::Identity,ECC_Visibility,FCollisionShape::MakeSphere(18)))
                    return Hit.bStartPenetrating?0.:FMath::Max(0.,static_cast<double>(Hit.Time)-5./FMath::Max(Length,1.));
                return 1.;
            };
            if(Snap||FMath::Abs(Controls.Shoulder-Controls.ShoulderTarget)>.1)CameraShoulder.Reset();
            const FVector Preferred=DesiredFor(1.);
            const double PreferredClear=ClearFor(Preferred);
            if(!Snap&&FMath::Abs(Controls.Shoulder-Controls.ShoulderTarget)<=.1)
            {
                const double OtherClear=CameraShoulder.NeedsAlternate(PreferredClear)?ClearFor(DesiredFor(-1.)):PreferredClear;
                CameraShoulder.Update(PreferredClear,OtherClear,Dt);
            }
            const double Scale=CameraShoulder.Scale;
            const FVector Aim=AimFor(Scale);
            const FVector Desired=Scale==1.?Preferred:DesiredFor(Scale);
            // The final blended position is swept too, including camera shake.
            const double Clear=Scale==1.?PreferredClear:ClearFor(Desired);
            const FVector Safe=CameraMotion.Resolve(Pivot,Desired,Clear,Dt,Snap);
            PreviousCameraOrigin=Origin;bCameraOriginReady=true;
            const FVector Look=Aim-Safe;
            const FRotator CameraRotation=Controls.View(Look.IsNearlyZero()?Aim-Desired:Look);
            SetActorLocationAndRotation(Safe,CameraRotation);
            // A sprint widens the view a little for the sense of speed; the strike pulse narrows it.
            const float Sprint=FMath::SmoothStep(2.8f,5.f,V->RenderedSpeed);
            Camera->SetFieldOfView(FMath::Lerp(Camera->FieldOfView,75.f-6.f*Cinematic+7.f*Sprint,static_cast<float>(MaskyrPresentationMath::DampingAlpha(FMath::Lerp(10.,4.,static_cast<double>(Sprint)),Dt))));
        }
    TArray<FMaskyrStepRequest> TalkRequests,StepRequests,SwingRequests;
    // Evaluate audience membership once per frame instead of once per listener.
    TSet<int32> AudienceSpeakers;
    if(Running&&VerticalLatest.IsSet())
        for(const auto& Candidate:VerticalLatest->Bodies)
            if(FMaskyrAudiencePresentation::Speaker(Candidate,VerticalLatest->Bodies))
                AudienceSpeakers.Add(Candidate.Id);
    Stage->BeginBodies();
    for(auto& Pulley:Pulleys)Pulley.RiderHeight=-1;
    if(VerticalLatest.IsSet())
        for(const auto& B:VerticalLatest->Bodies)
        {
            auto* V=Visuals.Find(B.Id);if(!V)continue;
            if(!B.bVisible)
            {
                if(Running&&V->GhostUntil>Now&&Stage->HasSkinned())
                {
                    // Struck from behind, a body goes to its knees and onto its face; without that
                    // clip it twists to fall away.
                    const bool bForward=V->bFallAway&&Stage->HasMoves();
                    const float Turn=V->bFallAway&&!bForward?static_cast<float>(MaskyrPresentationMath::BodyMotion::GhostTurn(Now-V->ImpactAt)):0.f;
                    const FQuat Fallen=FQuat(FVector::UpVector,FMath::DegreesToRadians(Turn))*V->Rotation;
                    if(!Stage->AddSkinnedBody(B.Id,B.Appearance,bForward?TEXT("fall_forward"):TEXT("grounded"),0,false,false,Running,
                        FTransform(Fallen,V->Position),false,-1.f,true)){Fail();return;}
                    TArray<FTransform> Burst;
                    if(FMaskyrStrikeFx::Impact(static_cast<float>(Now-V->ImpactAt),V->Position-FVector(0,0,100),Burst))Stage->AddEffect(Burst,false);
                }
                continue;
            }
            V->GhostUntil=0;
            V->bDetailed=FMaskyrArtStudy::Detailed(FVector::Dist(Origin,V->Position),V->bDetailed);
            if(V->bSwingPending)
            {
                V->bSwingPending=false;
                if(Running&&FVector::DistSquared(Origin,V->Position)<=600.*600.&&
                    (B.Id==VerticalLatest->OwnId||!GetWorld()->LineTraceTestByChannel(Origin,V->Position,ECC_Visibility)))
                    SwingRequests.Add({B.Id,V->Position});
            }
            // A climbing route says whether this body is running up, on the wall or stepping over the top.
            namespace Move=MaskyrPresentationMath::BodyMotion;
            Move::RouteSample Climb;FVector ClimbOut=FVector::ZeroVector;
            const FVector Stood=(V->Position-FVector(0,0,100))*.01;
            const bool Rising=V->Target.Z>=V->Start.Z-1.;
            // Hanging below a window sill is not a wall climb, even with a climb strip close by.
            const FWindowVisual* Sill=nullptr;bool bAtWindow=false;
            for(const auto& W:WindowVisuals)
            {
                const FVector P=V->Position-FVector(0,0,100)-W.Origin;
                const double Out=FVector::DotProduct(P,W.Normal),Side=FVector::DotProduct(P,FVector(-W.Normal.Y,W.Normal.X,0));
                bAtWindow|=Out>-150&&Out<140&&FMath::Abs(Side)<120&&FMath::Abs(P.Z)<110;
                if(B.Motion==TEXT("traversing")&&Out>=30&&Out<=120&&FMath::Abs(Side)<=70&&P.Z>=-100&&P.Z<=-45){Sill=&W;break;}
            }
            // Somebody on a pulley rides the rope up and swings in over the eaves.
            MaskyrPursuit::Ride Hoist;const FPulley* Rig=nullptr;
            if(Running&&B.Motion==TEXT("traversing"))
                for(auto& Pulley:Pulleys)
                {
                    const FVector2D From(Stood.X-Pulley.Foot.X,Stood.Y-Pulley.Foot.Y);
                    Hoist=MaskyrPursuit::OnPulley(-FVector2D::DotProduct(From,Pulley.Outward),
                        From.X*Pulley.Outward.Y-From.Y*Pulley.Outward.X,Stood.Z,Pulley.Top);
                    if(!Hoist.Stage)continue;
                    Rig=&Pulley;Pulley.RiderHeight=Stood.Z;Pulley.RiddenAt=Now;Sill=nullptr;break;
                }
            if(Running&&!Rig&&B.Motion==TEXT("traversing")&&!V->bStairWalk&&!V->bDoorWalk&&!V->bRouteJump&&!Sill&&Rising&&
               V->FallSpeed>=-30.f&&FindClimb(Stood,Climb,ClimbOut))
            {
                // Coming back over the edge is the way down, not a mantle.
                const FVector2D Across(Climb.Exit.X-Climb.Rim.X,Climb.Exit.Y-Climb.Rim.Y);
                if(Climb.Where==Move::Stage::TopOut&&
                   FVector2D::DotProduct(FVector2D(V->Target.X-V->Start.X,V->Target.Y-V->Start.Y),Across)<-1.)
                    Climb=Move::RouteSample();
            }
            const bool RunUp=Climb.Where==Move::Stage::Approach&&!bAtWindow;
            const bool Walking=Running&&(B.Motion==TEXT("grounded")||V->bDoorWalk||V->bStairWalk||RunUp)&&V->RenderedSpeed>.08f;
            V->Gait.Advance(Walking?V->RenderedSpeed:0,Dt);
            bool bFootfall=false;
            if(Walking)
            {
                // Heard as the foot lands in the clip; somebody out of view by the ground covered.
                const double Phase=Stage->GaitPhase(B.Id);
                bFootfall=Phase>=0.?V->Cadence.Contact(Phase):V->Cadence.Advance(V->RenderedSpeed*100.*FMath::Clamp(Dt,0.f,.1f),
                    FMaskyrLocomotion::Stride(FMaskyrLocomotion::FastWeight(V->RenderedSpeed))*50.);
            }
            else V->Cadence.Reset();
            if(bFootfall&&FVector::DistSquared(Origin,V->Position)<=1600.*1600.)
            {
                StepRequests.Add({B.Id,V->Position-FVector(0,0,95)});
                if(bNativeGame&&Options.Quality>0&&B.Position.Z<.1&&FVector::DistSquared(Origin,V->Position)<=1200.*1200.)
                    Dust.Add(V->Position-FVector(0,0,100),Now,V->RenderedSpeed,B.Id);
            }
            auto Pose=V->Gait.Sample(B.Id,V->Gait.Speed,Running?Now-ConnectedAt:0);
            const bool Speaker=AudienceSpeakers.Contains(B.Id);
            bool Listening=false;
            if(Running&&!Speaker)
                for(const auto& Candidate:VerticalLatest->Bodies)
                    if(AudienceSpeakers.Contains(Candidate.Id)&&FMaskyrAudiencePresentation::Listens(B,Candidate))
                    {Listening=true;break;}
            // A moment to settle before the hands start on the furniture; a seat or a bed is taken at once.
            const double Held=Now-V->ActivitySince-.25;
            const bool Seated=Running&&V->Activity==MaskyrActivity::Kind::Sit;
            const bool Lying=Running&&V->Activity==MaskyrActivity::Kind::Sleep;
            const bool Busy=Seated||Lying||(Running&&V->Activity!=MaskyrActivity::Kind::None&&Held>0.&&!Speaker);
            const bool Social=Running&&!Busy&&(V->bConversing||V->bWorking||Speaker||Listening)&&FMaskyrSocialPresentation::Eligible(B);
            const float SocialAlpha=static_cast<float>(MaskyrPresentationMath::DampingAlpha(4.,Dt));
            V->SocialBlend=FMath::Lerp(V->SocialBlend,Social?1.f:0.f,SocialAlpha);
            const double Activity=Speaker?1.:(V->bConversing&&!V->bWorking?.72:0.);
            const float Gesture=Social?static_cast<float>(MaskyrPresentationMath::SocialGesture::Sample(
                static_cast<uint32>(B.Id),FMath::Max(0.,Now-ConnectedAt),Activity*V->SocialBlend,Walking)):0.f;
            V->GestureBlend=FMath::Lerp(V->GestureBlend,Gesture,
                static_cast<float>(MaskyrPresentationMath::DampingAlpha(18.,Dt)));
            const FMaskyrStairCue* Brush=nullptr;
            int32 LeanSide=0;bool bComplaint=false;
            if(Running)
                for(const auto& Cue:VerticalLatest->StairCues)if(Cue.Id==B.Id)
                {
                    if(Cue.Kind==TEXT("brush"))Brush=&Cue;
                    if(Cue.Kind==TEXT("lean"))LeanSide=Cue.Side;
                    if(Cue.Kind==TEXT("complaint"))bComplaint=true;
                    if((Cue.Kind==TEXT("request")||Cue.Kind==TEXT("complaint"))&&
                       LastStairSpeech.FindRef(Cue.Id)!=Cue.Until&&FVector::DistSquared(Origin,V->Position)<600.*600.)
                    {
                        LastStairSpeech.Add(Cue.Id,Cue.Until);
                        TalkRequests.Add({B.Id,V->Position});
                    }
                }
            if(FMath::Abs(V->GestureBlend)>.001f)
            {
                Pose.GestureSide=V->GestureBlend>=0.f?1:-1;
                Pose.GestureArm=-28*FMath::Abs(V->GestureBlend);
                Pose.GestureElbow=22*FMath::Abs(V->GestureBlend);
            }
            const float HandGesture=Brush?Brush->Side*2.f:bComplaint?1.1f:V->GestureBlend;
            if(Brush){Pose.GestureSide=Brush->Side;Pose.GestureArm=-65;Pose.GestureElbow=18;}
            else if(bComplaint){Pose.GestureSide=1;Pose.GestureArm=-38;Pose.GestureElbow=32;}
            if(Running&&(B.Motion==TEXT("hanging")||B.Motion==TEXT("traversing")&&!V->bStairWalk&&!V->bDoorWalk&&!V->bRouteJump))
            {Pose.Arm=50;Pose.Leg=20;Pose.Elbow=35;}
            if(Running&&(B.Motion==TEXT("airborne")||V->bRouteJump)){Pose.Leg=35;Pose.Knee=40;Pose.Arm=25;}
            const float Confirmed=Running&&B.Id==VerticalLatest->OwnId?
                FMaskyrPresentation::EliminationPhase(VerticalLatest->Tick,VerticalLatest->ProtectedUntil,FMath::Min(1.f,V->Elapsed*30.f)):-1.f;
            const float Strike=Confirmed>=0?Confirmed:Running?V->Strike.Sample(VerticalLatest->Tick+FMath::Min(1.f,V->Elapsed*30.f)):-1.f;
            if(Strike>=0){const double Extension=FMath::Sin(PI*Strike);Pose.Arm=45*Extension;Pose.Elbow=30*Extension;}
            else if(Running&&B.bWindup){Pose.Arm=45;Pose.Elbow=30;}
            if(Running&&B.bStaggered){Pose.BodyRoll=12;Pose.Bob=-12;}
            if(Social&&V->SocialBlend>.7f&&IsValid(Audio)&&Now>=V->NextTalk)
            {
                const uint32 Seed=static_cast<uint32>(B.Id)*2654435761u;
                V->NextTalk=Now+3.0+(Seed%301u)/100.0;
                if(FVector::DistSquared(Origin,V->Position)<=600.0*600.0&&
                   (B.Id==VerticalLatest->OwnId||!GetWorld()->LineTraceTestByChannel(Origin,V->Position,ECC_Visibility)))
                    TalkRequests.Add({B.Id,V->Position});
            }
            // A short lunge into the swing, then lean into speed and turns; all cosmetic and bounded.
            FVector Ahead=V->Rotation.RotateVector(FVector(0,1,0));
            FQuat BodyRotation=V->Rotation;
            FVector Lunged=V->Position+FVector(Ahead.X,Ahead.Y,0).GetSafeNormal()*FMaskyrStrikeFx::Lunge(Strike);
            const FMaskyrVerticalBody* Mark=nullptr;const FVisual* MarkVisual=nullptr;bool bRearStrike=false;
            if(Strike>=0)
            {
                // Takedown: the attacker closes on whoever stands ahead of the blade.
                // Chosen from public pose only, so it says nothing about who is a player.
                double Nearest=230.;
                for(const auto& Other:VerticalLatest->Bodies)
                {
                    const auto* OV=Visuals.Find(Other.Id);
                    // The one just struck stays the mark while its body is still falling.
                    if(Other.Id==B.Id||!OV||!(Other.bVisible?Other.Motion==TEXT("grounded"):OV->GhostUntil>Now))continue;
                    FVector Delta=OV->Position-V->Position;Delta.Z=0;
                    const double Distance=Delta.Size();
                    if(Distance<1.||Distance>Nearest||FVector2D::DotProduct(FVector2D(Delta.X,Delta.Y)/Distance,FVector2D(Ahead.X,Ahead.Y).GetSafeNormal())<.45)continue;
                    Nearest=Distance;Mark=&Other;MarkVisual=OV;
                }
                if(Mark&&MarkVisual)
                {
                    const FVector Theirs=MarkVisual->Position*.01,Mine=V->Position*.01;
                    bRearStrike=Move::RearTakedown({Mine.X,Mine.Y,Mine.Z},{Theirs.X,Theirs.Y,Theirs.Z},{Mark->Facing.X,Mark->Facing.Y,0});
                    const Move::Vec Spot=Move::TakedownStand({Theirs.X,Theirs.Y,Theirs.Z},{Mark->Facing.X,Mark->Facing.Y,0},bRearStrike);
                    FVector Offset=FVector(Spot.X,Spot.Y,Spot.Z)*100.-V->Position;Offset.Z=0;Offset=Offset.GetClampedToMaxSize(100.);
                    const float Slip=FMath::SmoothStep(0.f,.6f,Strike);
                    Lunged=V->Position+Offset*Slip;
                    FVector ToMark=MarkVisual->Position-Lunged;ToMark.Z=0;
                    if(!ToMark.IsNearlyZero())
                    {
                        BodyRotation=FQuat::Slerp(V->Rotation,FMaskyrSkeletalPose::FacingRotation(FVector2D(ToMark.X,ToMark.Y)),Slip).GetNormalized();
                        Ahead=ToMark.GetSafeNormal();
                    }
                }
            }
            // The own head follows the camera, within the neck and spine range; the body keeps running the other way.
            if(B.Id==VerticalLatest->OwnId)
            {
                const float Wanted=Running&&Strike<0&&B.Motion!=TEXT("traversing")&&!B.bStaggered?
                    static_cast<float>(FMaskyrViewControls::LookOffset(V->Rotation.Rotator().Yaw+90.,Controls.Yaw)):0.f;
                V->HeadYaw=FMath::FInterpTo(V->HeadYaw,Wanted,FMath::Clamp(Dt,0.f,.25f),14.f);
            }
            else
            {
                // Look briefly toward the closest plausible partner, within the neck range.
                float Wanted=0.f;
                double Nearest=5.5;
                const FVector Forward=V->Rotation.RotateVector(FVector(0,1,0));
                if(Social||Seated)
                    for(const auto& Other:VerticalLatest->Bodies)
                    {
                        if(Seated)
                        {
                            // Those listening turn to whoever speaks on their seat, the speaker to a neighbour.
                            const auto* Next=Visuals.Find(Other.Id);
                            if(Other.Id==B.Id||!Next||!Seats.IsValidIndex(V->Seat)||!Seats.IsValidIndex(Next->Seat)||
                               Seats[Next->Seat].Piece!=Seats[V->Seat].Piece||!(Next->bTalking||V->bTalking))continue;
                        }
                        else if(!FMaskyrSocialPresentation::Pair(B,Other)&&
                           !(Listening&&FMaskyrAudiencePresentation::Listens(B,Other)))continue;
                        const FVector Delta=Other.Position-B.Position;
                        const double Distance=FVector2D(Delta.X,Delta.Y).Size();
                        if(Distance<.1||Distance>=Nearest)continue;
                        const double Dot=Forward.X*Delta.X+Forward.Y*Delta.Y;
                        const double Cross=Forward.X*Delta.Y-Forward.Y*Delta.X;
                        Wanted=FMath::Clamp(static_cast<float>(FMath::RadiansToDegrees(FMath::Atan2(Cross,Dot))),-45.f,45.f);
                        Nearest=Distance;
                    }
                Wanted*=static_cast<float>(MaskyrPresentationMath::SocialGesture::Attention(
                    static_cast<uint32>(B.Id),FMath::Max(0.,Now-ConnectedAt)));
                V->HeadYaw=FMath::Lerp(V->HeadYaw,Wanted,static_cast<float>(MaskyrPresentationMath::DampingAlpha(8.,Dt)));
                Pose.HeadYaw+=V->HeadYaw;
            }
            const bool bGrounded=Running&&!B.bStaggered&&(B.Motion==TEXT("grounded")||V->bStairWalk||V->bDoorWalk);
            const float Push=static_cast<float>(V->Push.Pitch(V->Gait.Speed,FMath::Clamp(Dt,0.f,.1f)));
            const FQuat TargetLean=(bGrounded?FMaskyrLean::Local(V->Gait.Speed,V->YawRate,Push):FQuat::Identity)*
                FQuat(FVector::ForwardVector,FMath::DegreesToRadians(LeanSide*14.f));
            V->TorsoLean=FQuat::Slerp(V->TorsoLean,TargetLean,
                static_cast<float>(MaskyrPresentationMath::DampingAlpha(12.,Dt))).GetNormalized();
            const FQuat Lean=V->TorsoLean;
            if(Strike>=0)
            {
                TArray<FTransform> Arc;
                if(FMaskyrStrikeFx::Slash(Strike,Lunged-FVector(0,0,100),FVector2D(Ahead.X,Ahead.Y),Arc))Stage->AddEffect(Arc,true);
                if(B.Id==VerticalLatest->OwnId&&Strike>=.62f&&!V->bPeakShaken){V->bPeakShaken=true;CameraShake.Trigger(Now,4.f);}
            }
            else V->bPeakShaken=false;
            // A body on a wall faces it and reaches for it; the route gives the wall, the stones the grips.
            bool bFacingWall=false;
            FMaskyrHandTargets Hands;
            Move::Limbs Wanted;
            float MantlePhase=-1.f,ClimbPhase=-1.f;
            // A clamber from the top of a climb starts with the feet already level with the edge,
            // halfway through the clip made for it.
            const bool bMoves=Stage->HasMoves();
            const auto Over=[bMoves](double Progress){return static_cast<float>(bMoves?.5+.5*Progress:Progress);};
            FVector Shift=FVector::ZeroVector;
            const Move::Vec At{Stood.X,Stood.Y,Stood.Z};
            bool bOnRope=false;
            if(Rig&&!B.bStaggered)
            {
                BodyRotation=V->WallFacing.Update(BodyRotation,Rig->Outward,Dt);
                bFacingWall=true;
                if(Hoist.Stage==2)MantlePhase=Over(Hoist.Phase);
                else
                {
                    bOnRope=true;
                    const FVector Inward(-Rig->Outward.X,-Rig->Outward.Y,0);
                    const Move::Vec Left=Move::LeftOf({Inward.X,Inward.Y,0});
                    const FVector Rope=Rig->Foot+Inward*.2+FVector(0,0,Stood.Z);
                    const auto Grip=[&](double Side,double Up)
                    {return Move::Vec{Rope.X+Left.X*Side,Rope.Y+Left.Y*Side,Rope.Z+Up};};
                    Wanted.Hand[0]=Grip(.03,1.55);Wanted.Hand[1]=Grip(-.03,1.8);
                    Wanted.Foot[0]=Grip(.07,.12);Wanted.Foot[1]=Grip(-.07,.2);
                    // The first stretch still shows the kick that freed the counterweight.
                    if(Stood.Z<.8)Wanted.Foot[1]={Rig->Foot.X+Inward.X*.35,Rig->Foot.Y+Inward.Y*.35,.35};
                    for(int32 I=0;I<2;++I)Wanted.HandWeight[I]=Wanted.FootWeight[I]=1.;
                }
            }
            else if(Climb.Where==Move::Stage::Wall&&!B.bStaggered)
            {
                const FVector2D Out(ClimbOut.X,ClimbOut.Y);
                if(!Out.IsNearlyZero())
                {
                    BodyRotation=V->WallFacing.Update(BodyRotation,Out,Dt);
                    bFacingWall=true;
                    // The clip's left hand reaches as the placed one does.
                    ClimbPhase=static_cast<float>(FMath::Frac(At.Z/Move::ClimbStride-.6));
                    Wanted=Move::ClimbPose(At,{ClimbOut.X,ClimbOut.Y,0},Climb.Rim,Climb.Exit,
                        ClimbHolds.GetData(),ClimbHolds.Num());
                    const Move::Vec Left=Move::LeftOf({-ClimbOut.X,-ClimbOut.Y,0});
                    Shift=(-ClimbOut*Wanted.IntoWall+FVector(Left.X,Left.Y,0)*Wanted.Sway)*100.;
                }
            }
            else if(Climb.Where==Move::Stage::TopOut)
            {
                MantlePhase=Over(Climb.Progress);
                const FVector2D Across(Climb.Exit.X-Climb.Rim.X,Climb.Exit.Y-Climb.Rim.Y);
                if(!Across.IsNearlyZero())
                {
                    BodyRotation=V->WallFacing.Update(BodyRotation,-Across.GetSafeNormal(),Dt);
                    bFacingWall=true;
                }
            }
            // The outside sill carries both hands while the feet brace against the wall below.
            const bool bOnSill=Sill!=nullptr;
            if(Sill)
            {
                const auto& W=*Sill;
                const FVector P=V->Position-FVector(0,0,100)-W.Origin;
                const FVector Tangent(-W.Normal.Y,W.Normal.X,0);
                const double Out=FVector::DotProduct(P,W.Normal),Middle=FMath::Clamp(FVector::DotProduct(P,Tangent),-40.,40.);
                BodyRotation=FMaskyrSkeletalPose::FacingRotation(FVector2D(-W.Normal.X,-W.Normal.Y));
                bFacingWall=true;
                // Facing the room, the body's left is along the window tangent.
                for(int32 I=0;I<2;++I)
                {
                    const double Sign=I==0?1.:-1.;
                    const FVector Hand=W.Origin+W.Normal*4.+Tangent*(Middle+Sign*24.)+FVector(0,0,83);
                    const FVector Foot=W.Origin+W.Normal*8.+Tangent*(Middle+Sign*16.)+FVector(0,0,P.Z+(I==0?28:50));
                    Wanted.Hand[I]={Hand.X*.01,Hand.Y*.01,Hand.Z*.01};Wanted.HandWeight[I]=1.;
                    Wanted.Foot[I]={Foot.X*.01,Foot.Y*.01,Foot.Z*.01};Wanted.FootWeight[I]=1.;
                }
                Shift=-W.Normal*FMath::Max(0.,Out-36.);
            }
            // A hanging body holds the edge its facing and height put it on.
            V->Ledge=Running&&B.Motion==TEXT("hanging")?
                Move::FindLedge(Ledges.GetData(),Ledges.Num(),At,{B.Facing.X,B.Facing.Y,0},V->Ledge):-1;
            const bool bOnLedge=V->Ledge>=0&&!B.bStaggered;
            if(bOnLedge)
            {
                const Move::Ledge& Edge=Ledges[V->Ledge];
                const FVector2D Out(Edge.Outward.X,Edge.Outward.Y);
                BodyRotation=V->WallFacing.Update(BodyRotation,Out,Dt);
                bFacingWall=true;
                Wanted=Move::HangPose(At,Edge,V->MotionSampleSpeed>.15f);
                Shift=-FVector(Out.X,Out.Y,0)*Wanted.IntoWall*100.;
                MantlePhase=static_cast<float>(Move::LedgePhase(Edge,At));
            }
            // A spring, a leap or a catch is drawn whole, from the hold left to the one reached (#342).
            bool bTravelling=false;
            if(V->WallMove!=Move::Travel::None)
            {
                const double Drawn=VerticalLatest->Tick-FrameGap*(1.-(V->Duration>0.f?V->Elapsed/V->Duration:1.f));
                const double Phase=(Drawn-V->MoveStart)/V->MoveTicks;
                if(V->MoveReaches==-2)
                {
                    V->MoveReaches=LedgeHeldAt(V->MoveTo,B.Facing);
                    V->MoveLeaves=V->WallMove==Move::Travel::Reach||V->WallMove==Move::Travel::Catch?-1:LedgeHeldAt(V->MoveFrom,B.Facing);
                }
                // It ends once the body has settled under the new hold, or has gone on from it.
                const bool bOver=Phase>=1.&&(Drawn>V->MoveStart+V->MoveTicks+4||FVector::DistSquared(Stood,V->MoveTo)>.0036);
                if(!Running||B.Motion!=TEXT("hanging")||B.bStaggered||bOver||!Ledges.IsValidIndex(V->MoveReaches))
                    V->WallMove=Move::Travel::None;
                else
                {
                    const Move::Ledge& Edge=Ledges[V->MoveReaches];
                    const Move::Travelling Leaping=Move::TravelPose(V->WallMove,At,
                        {V->MoveFrom.X,V->MoveFrom.Y,V->MoveFrom.Z},{V->MoveTo.X,V->MoveTo.Y,V->MoveTo.Z},
                        Ledges.IsValidIndex(V->MoveLeaves)?&Ledges[V->MoveLeaves]:nullptr,Edge,Phase);
                    BodyRotation=V->WallFacing.Update(BodyRotation,FVector2D(Edge.Outward.X,Edge.Outward.Y),Dt);
                    bFacingWall=bTravelling=true;
                    Wanted=Leaping.Body;
                    Shift=FVector(Leaping.Offset.X,Leaping.Offset.Y,Leaping.Offset.Z)*100.;
                    V->WallShift=Shift;V->Ledge=V->MoveReaches;
                    MantlePhase=-1.f;
                }
            }
            // A body dropping on someone leads with the blade.
            const bool bPlunging=Running&&B.Motion==TEXT("airborne")&&B.bWindup;
            if(bPlunging)Wanted=Move::PlungePose(At,{Ahead.X,Ahead.Y,0});
            if(!bFacingWall)V->WallFacing.Reset();
            // A takedown puts one hand on the shoulder and drives the blade in with the other.
            if(Strike>=0&&Mark)
            {
                const FVector Victim=(MarkVisual->Position-FVector(0,0,100))*.01;
                const FVector From=(Lunged-FVector(0,0,100))*.01;
                const Move::Vec Forward{Mark->Facing.X,Mark->Facing.Y,0};
                Wanted=Move::TakedownPose({From.X,From.Y,From.Z},{Victim.X,Victim.Y,Victim.Z},Forward,bRearStrike,Strike);
                const FVector Toward=Ahead.GetSafeNormal2D();
                const Move::Vec Left=Move::LeftOf({Toward.X,Toward.Y,0});
                for(int32 I=0;I<2;++I)
                {
                    // Too far to touch: keep the plain swing rather than stretch the arm.
                    const Move::Vec Shoulder=Move::Add({From.X,From.Y,From.Z+1.4},Move::Scale(Left,I==0?.18:-.18));
                    const double Gap=Move::Length(Move::Sub(Wanted.Hand[I],Shoulder));
                    Wanted.HandWeight[I]*=1.-Move::Smooth(.6,.9,Gap);
                }
            }
            // A load is held in both hands, unless the wall or the blade needs them.
            if(!bFacingWall&&!bOnSill&&Strike<0&&!B.bStaggered)
                for(const auto& M:VerticalLatest->Movables)
                {
                    EMaskyrMovableKind Kind;
                    if(M.Holder!=B.Id||M.State!=TEXT("carried")||!FMaskyrMovableModel::KindFromName(M.Kind,Kind))continue;
                    const FVector Toward=BodyRotation.RotateVector(FVector(0,1,0));
                    Wanted=Move::CarryPose(At,{Toward.X,Toward.Y,0},FMaskyrMovableModel::HalfWide(Kind));
                }
            const float LimbAlpha=static_cast<float>(MaskyrPresentationMath::DampingAlpha(16.,Dt));
            V->WallShift=FMath::Lerp(V->WallShift,Shift,static_cast<float>(MaskyrPresentationMath::DampingAlpha(12.,Dt)));
            Lunged+=V->WallShift;
            // The hips go back onto the seat: the server keeps a seated body just in front of it.
            V->SeatBlend=FMath::Lerp(V->SeatBlend,Seated?1.f:0.f,static_cast<float>(MaskyrPresentationMath::DampingAlpha(Seated?4.:8.,Dt)));
            Lunged-=BodyRotation.RotateVector(FVector(0,35,0))*V->SeatBlend;
            // Onto the mattress and turned along it, and off it again.
            V->LieBlend=FMath::Lerp(V->LieBlend,Lying?1.f:0.f,static_cast<float>(MaskyrPresentationMath::DampingAlpha(6.,Dt)));
            if(V->LieBlend>.002f&&Beds.IsValidIndex(V->LastBed))
            {
                const FActivitySpot& Bed=Beds[V->LastBed];
                const MaskyrActivity::Rest Down=MaskyrActivity::LyingRoot(Bed.Lie.X,Bed.Lie.Y,Bed.Stand.Z,Bed.Head.X,Bed.Head.Y);
                // The body's place is measured from 100 above its feet.
                Lunged=FMath::Lerp(Lunged,FVector(Down.X,Down.Y,Down.Z)*100.+FVector(0,0,100),V->LieBlend);
                BodyRotation=FQuat::Slerp(BodyRotation,FMaskyrSkeletalPose::FacingRotation(FVector2D(Down.FaceX,Down.FaceY)),V->LieBlend);
            }
            // Targets are remembered relative to the body, so releasing a grip fades out.
            FMaskyrLimbTargets Limbs;
            for(int32 I=0;I<4;++I)
            {
                const Move::Vec& Goal=I<2?Wanted.Hand[I]:Wanted.Foot[I-2];
                const float Weight=static_cast<float>(I<2?Wanted.HandWeight[I]:Wanted.FootWeight[I-2]);
                if(Weight>0.f)
                {
                    const FVector Wanting=FVector(Goal.X,Goal.Y,Goal.Z)*100.;
                    // On a wall hands and feet travel to a new hold rather than appear on it.
                    // A whole movement already says where they are at each moment.
                    if(bOnLedge&&!bTravelling&&V->LimbWeights[I]>.05f)
                        V->LimbGoals[I]=FMath::Lerp(V->LimbGoals[I],Wanting,MaskyrPresentationMath::DampingAlpha(22.,Dt));
                    else V->LimbGoals[I]=Wanting;
                    V->LimbOffsets[I]=V->LimbGoals[I]-V->Position;
                }
                V->LimbWeights[I]=bTravelling?Weight:FMath::Lerp(V->LimbWeights[I],Weight,LimbAlpha);
                Limbs.Target[I]=V->Position+V->LimbOffsets[I];
                Limbs.Weight[I]=V->LimbWeights[I];
            }
            const FVector Feet=(Lunged-FVector(0,0,100))*.01;
            // Both residents and visitors reach for the visible handle while
            // passing through an entrance. Wall contacts retain priority.
            if(bGrounded&&!bFacingWall&&!bOnSill&&!Social&&!Seated&&!Lying&&Strike<0.f)
            {
                const FVector Shoulder=Feet*100.+FVector(0,0,135);
                const FVector Forward=BodyRotation.RotateVector(FVector(0,1,0));
                float Best=0.f;
                for(const auto& Door:PalaceDoors)
                {
                    if(Door.Opening<=0.f)continue;
                    const float Yaw=Door.Side<0?90.f*Door.Opening:180.f-90.f*Door.Opening;
                    const FQuat Rotation=FRotator(0,Yaw,0).Quaternion();
                    const FVector Normal=Rotation.RotateVector(FVector(0,1,0));
                    const float Face=FVector::DotProduct(Shoulder-Door.Hinge,Normal)>=0?1.f:-1.f;
                    const FVector Handle=Door.Hinge+Rotation.RotateVector(FVector(103,Face*9,115));
                    const FVector Delta=Handle-Shoulder;
                    const FVector2D Horizontal(Delta.X,Delta.Y);
                    const float Facing=FVector2D::DotProduct(Horizontal.GetSafeNormal(),FVector2D(Forward.X,Forward.Y));
                    const float Weight=MaskyrDoorMotion::ContactWeight(Delta.Size(),Facing);
                    if(Weight<=Best)continue;
                    const int32 Side=Move::NearerSide({0,0,0},{Forward.X,Forward.Y,0},{Delta.X,Delta.Y,Delta.Z});
                    Hands=FMaskyrHandTargets();
                    Hands.World[Side]=Handle;Hands.Weight[Side]=Weight;Best=Weight;
                }
                // A hand goes to the ring of a leaf as it starts to swing or as it is drawn to.
                for(const auto& Visual:DoorVisuals)
                {
                    if(Visual.Door.Hatch||Visual.Opening<=0.f||Visual.Opening>=1.f)continue;
                    const auto Swing=MaskyrDoorMotion::Leaf(Visual.Door,Visual.Door.Home?1:-1,Visual.Opening);
                    const FVector Handle=FVector(Swing.HingeX+Swing.DirX*(Swing.Length-.16f),Swing.HingeY+Swing.DirY*(Swing.Length-.16f),
                        Visual.Door.Floor+1.12f)*100.;
                    const FVector Delta=Handle-Shoulder;
                    const float Facing=FVector2D::DotProduct(FVector2D(Delta.X,Delta.Y).GetSafeNormal(),FVector2D(Forward.X,Forward.Y));
                    const float Weight=MaskyrDoorMotion::ContactWeight(Delta.Size(),Facing);
                    if(Weight<=Best)continue;
                    const int32 Side=Move::NearerSide({0,0,0},{Forward.X,Forward.Y,0},{Delta.X,Delta.Y,Delta.Z});
                    Hands=FMaskyrHandTargets();
                    Hands.World[Side]=Handle;Hands.Weight[Side]=Weight;Best=Weight;
                }
            }
            // Stairs keep the ground gait and foot cadence while following
            // the observed authored path, including descending flights.
            const FTransform BodyTransform(BodyRotation,Lunged);
            const FString Motion=bPlunging?FString(TEXT("plunge")):V->bRouteJump?FString(TEXT("airborne")):(V->bStairWalk||V->bDoorWalk||RunUp)?FString(TEXT("grounded")):
                MantlePhase>=0.f?FString(TEXT("mantle")):(bFacingWall&&(bOnSill||bOnLedge||bOnRope||bTravelling))?FString(TEXT("hang")):
                (bFacingWall&&Climb.Where==Move::Stage::Wall)?FString(TEXT("wall")):
                B.Motion==TEXT("traversing")&&V->FallSpeed<-150.f?FString(TEXT("descending")):B.Motion;
            if(Stage->HasSkinned())
            {
                if(!Stage->AddSkinnedBody(B.Id,B.Appearance,Motion,(B.Motion==TEXT("grounded")||V->bDoorWalk||V->bStairWalk||RunUp)?V->Gait.Speed:B.Speed,B.bWindup&&!bPlunging,B.bStaggered,Running,BodyTransform,Seated?V->bTalking:Social&&V->SocialBlend>.55f,Strike,false,V->HeadYaw,HandGesture,Lean,Hands,
                    // Through a leap the trunk is held still; hands and feet are placed one by one.
                    bTravelling?0.f:MaskyrPresentationMath::ClimbRate(FMath::Max(0.f,V->FallSpeed)*.01f,V->RenderedSpeed),
                    Busy?V->Activity:MaskyrActivity::Kind::None,Busy?MaskyrActivity::Phase(V->Activity,Held):0.f,Limbs,
                    MantlePhase>=0.f?MantlePhase:ClimbPhase)){Fail();return;}
            }
            else Stage->AddBody(B.Appearance,Pose,V->bDetailed,FTransform(BodyRotation*Lean,Lunged));
        }
    Dust.Prune(Now);
    RenderPulleys(Now);
    if(Running&&bNativeGame)RenderLoose(Now);
    if(Running&&bNativeGame&&Own&&Own->Motion==TEXT("grounded")&&Focused&&!Controls.bMenu&&VerticalLatest->bAlive)
    {
        if(GrabAnchorsFor!=VerticalLinks.Num())
        {
            GrabAnchors.Reset();
            for(const auto& L:VerticalLinks)
                if(L.bClimb&&!L.Outward.IsNearlyZero())GrabAnchors.Add({L.Id,L.Entry,L.Exit,L.Outward});
            GrabAnchorsFor=VerticalLinks.Num();
        }
        const FVector2D Wanted=Controls.Axes(int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S)),
            int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A)),true,true);
        const bool bSprint=PC->IsInputKeyDown(EKeys::LeftShift)||PC->IsInputKeyDown(EKeys::RightShift);
        const int32 Hint=FMaskyrGrabAssist::Choose(Own->Position,Wanted,bSprint,GrabAnchors);
        if(const auto* Anchor=GrabAnchors.FindByPredicate([Hint](const FMaskyrGrabAssist::FAnchor& A){return A.Id==Hint;}))
        {
            TArray<FTransform> Ring;
            if(FMaskyrGrabAssist::Marker(*Anchor,Now,Ring))Stage->AddEffect(Ring,true);
        }
    }
    if(Running&&bNativeGame&&Options.Quality>0)Stage->AddDust(Dust.Sample(Now,Origin));
    if(Running)PiazzaLife.Draw(*Stage,VerticalLatest.GetValue(),Origin,Dt,Now);
    else PiazzaLife.Reset();
    if(!Stage->EndBodies()){Fail();return;}
    if(IsValid(Audio)){if(Running){Audio->PlaySteps(Origin,StepRequests);Audio->PlayConversations(Origin,TalkRequests);Audio->PlaySwings(Origin,SwingRequests);}else if(bTerminal||bFailed)Audio->Stop();}
    // The native HUD draws the selected visible body's marker, never a hidden role.
    if(!bNativeGame&&Running&&LockedId)
        if(const auto* L=Visuals.Find(LockedId);L&&L->bVisible)
            DrawDebugCircle(GetWorld(),L->Position-FVector(0,0,96),48,24,FColor::Yellow,false,-1,0,2,FVector::ForwardVector,FVector::RightVector,false);
    if(!Running||!Own||!Own->bVisible||!Socket.IsValid()||Now<NextInput)return;
    // Keep a true 30 Hz: scheduling from the frame time would round up to 20 Hz at 60 fps.
    NextInput=FMath::Max(NextInput+1.0/30,Now+1.0/60);
    const bool Active=Focused&&!Controls.bMenu&&VerticalLatest->StunnedUntil<=VerticalLatest->Tick;
    auto Axes=Controls.Axes(Active?int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S)):0,
        Active?int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A)):0,Active,true);
    FString Message;
    if(bReviewTraining)Axes=FVector2D(VerticalLatest->Tick<180?1:0,0);
    const FString Action=Active&&!bReviewTraining?
        (VerticalAction==TEXT("none")&&PC->IsInputKeyDown(EKeys::LeftControl)?FString(TEXT("yield")):VerticalAction):FString(TEXT("none"));
    const bool Run=bReviewTraining?VerticalLatest->Tick>=90&&VerticalLatest->Tick<180:
        Active&&(PC->IsInputKeyDown(EKeys::LeftShift)||PC->IsInputKeyDown(EKeys::RightShift));
    if(FMaskyrVerticalWire::Input(HighestSent,VerticalLatest->Ack,Axes.X,Axes.Y,Run,Action,
        (Action==TEXT("strike")||Action==TEXT("social")||Action==TEXT("use"))?VerticalActionTarget:0,
        (Action==TEXT("traverse")||Action==TEXT("use"))?VerticalActionLink:0,Message))
    {Socket->Send(Message);VerticalAction=TEXT("none");VerticalActionTarget=VerticalActionLink=0;}
}

bool AMaskyrPracticeView::LockedScreenAnchor(FVector& World) const
{
    if(!bNativeGame||bFailed||bTerminal||!LockedId||Controls.bMenu)return false;
    const auto* V=Visuals.Find(LockedId);
    if(!V||!V->bVisible||!GetWorld())return false;
    World=V->Position+FVector(0,0,78);
    return !GetWorld()->LineTraceTestByChannel(GetActorLocation(),World,ECC_Visibility);
}


int32 AMaskyrPracticeView::StairCueHint() const
{
    if(!VerticalLatest.IsSet())return 0;
    const auto& Frame=VerticalLatest.GetValue();
    const auto* Own=Frame.Bodies.FindByPredicate([&Frame](const auto& B){return B.Id==Frame.OwnId;});
    if(!Own)return 0;
    for(const auto& Cue:Frame.StairCues)
    {
        if(Cue.Kind!=TEXT("request")&&Cue.Kind!=TEXT("complaint"))continue;
        const auto* Body=Frame.Bodies.FindByPredicate([&Cue](const auto& B){return B.Id==Cue.Id&&B.bVisible;});
        if(Body&&FVector::DistSquared(Own->Position,Body->Position)<400.*400.)
            return Cue.Kind==TEXT("request")?1:2;
    }
    return 0;
}
