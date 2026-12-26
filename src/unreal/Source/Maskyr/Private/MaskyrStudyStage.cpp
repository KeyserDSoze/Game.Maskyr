#include "MaskyrStudyStage.h"
#include "Components/SceneComponent.h"
#include "Components/SkeletalMeshComponent.h"
#include "Engine/SkeletalMesh.h"
#include "Animation/AnimSequence.h"
#include "Animation/AnimSingleNodeInstance.h"
#include "Animation/Skeleton.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "CollisionQueryParams.h"
#include "HAL/PlatformTime.h"
#include "Materials/MaterialInterface.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/PackageName.h"
#include "MaskyrBlendAnimInstance.h"
#include "MaskyrLooks.h"

AMaskyrStudyStage::AMaskyrStudyStage()
{
    SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("StudyRoot")));
    PrimaryActorTick.bCanEverTick=false;
    StaticBatches.SetNum(BatchCount);BodyBatches.SetNum(BatchCount);Pending.SetNum(BatchCount);
}
int32 AMaskyrStudyStage::Key(const FMaskyrStudyPart& P)
{return static_cast<int32>(P.Shape)*static_cast<int32>(EMaskyrStudyTone::Count)+static_cast<int32>(P.Tone);}
bool AMaskyrStudyStage::InitMaterials()
{
    if(Materials.Num()!=0)return Materials.Num()==static_cast<int32>(EMaskyrStudyTone::Count);
    auto* Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrStudyDetailV3.M_MaskyrStudyDetailV3"));
    if(!Base)Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy"));
    if(!Base)Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
    if(!Base)return false;
    auto* SmokeBase=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrSmoke.M_MaskyrSmoke"));
    bSmokeMaterial=SmokeBase!=nullptr;
    for(int32 I=0;I<static_cast<int32>(EMaskyrStudyTone::Count);++I)
    {
        const auto Tone=static_cast<EMaskyrStudyTone>(I);
        auto* M=UMaterialInstanceDynamic::Create((Tone==EMaskyrStudyTone::Smoke||Tone==EMaskyrStudyTone::Dust)&&SmokeBase?SmokeBase:Base,this);
        if(!M){Materials.Reset();return false;}
        M->SetVectorParameterValue(TEXT("Color"),FMaskyrArtStudy::Color(Tone));
        M->SetScalarParameterValue(TEXT("Roughness"),FMaskyrArtStudy::Roughness(Tone));
        M->SetScalarParameterValue(TEXT("Metallic"),Tone==EMaskyrStudyTone::Metal?.65f:0.f);
        if(Tone==EMaskyrStudyTone::Smoke)M->SetScalarParameterValue(TEXT("Opacity"),.10f);
        if(Tone==EMaskyrStudyTone::Dust)M->SetScalarParameterValue(TEXT("Opacity"),.18f);
        Materials.Add(M);
    }
    return true;
}
UInstancedStaticMeshComponent* AMaskyrStudyStage::Batch(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Index)
{
    if(Batches[Index])return Batches[Index];
    if(!InitMaterials())return nullptr;
    const int32 Count=static_cast<int32>(EMaskyrStudyTone::Count);
    const TCHAR* Paths[]={TEXT("/Engine/BasicShapes/Cube.Cube"),TEXT("/Engine/BasicShapes/Sphere.Sphere"),
        TEXT("/Engine/BasicShapes/Cylinder.Cylinder")};
    auto* Mesh=LoadObject<UStaticMesh>(nullptr,Paths[Index/Count]);
    if(!Mesh)return nullptr;
    auto* C=NewObject<UInstancedStaticMeshComponent>(this);
    AddInstanceComponent(C);C->SetupAttachment(GetRootComponent());
    C->SetMobility(EComponentMobility::Movable);C->SetStaticMesh(Mesh);C->SetMaterial(0,Materials[Index%Count]);
    C->SetCollisionEnabled(ECollisionEnabled::NoCollision);C->SetGenerateOverlapEvents(false);
    C->SetCanEverAffectNavigation(false);C->RegisterComponent();
    Batches[Index]=C;return C;
}
bool AMaskyrStudyStage::Fill(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 I,const TArray<FTransform>& Values)
{
    if(Values.IsEmpty())
    {
        if(Batches[I]&&Batches[I]->GetInstanceCount())Batches[I]->ClearInstances();
        return true;
    }
    auto* C=Batch(Batches,I);if(!C)return false;
    if(C->GetInstanceCount()!=Values.Num())
    {
        C->ClearInstances();C->AddInstances(Values,false,true,false);
        return C->GetInstanceCount()==Values.Num();
    }
    return C->BatchUpdateInstancesTransforms(0,Values,true,true,true);
}
bool AMaskyrStudyStage::BuildMap(bool bCourtyard)
{
    TArray<FMaskyrStudyPart> Parts;FMaskyrArtStudy::Courtyard(bCourtyard,Parts);
    TArray<TArray<FTransform>> Groups;Groups.SetNum(BatchCount);
    for(const auto& P:Parts)Groups[Key(P)].Add(P.Transform);
    for(int32 I=0;I<BatchCount;++I)if(!Fill(StaticBatches,I,Groups[I]))return false;
    return true;
}
bool AMaskyrStudyStage::EnableSkinned(bool bExpanded)
{
    if(bSkinned)return SkinnedMeshes.Num()==(bExpanded?8:4);
    const TCHAR* Names[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    const TCHAR* Clips[]={TEXT("idle"),TEXT("walk"),TEXT("run"),TEXT("strike"),TEXT("hit"),TEXT("down"),TEXT("respawn"),TEXT("parry"),TEXT("climb"),TEXT("jump"),TEXT("stun"),TEXT("talk_idle"),TEXT("talk_walk"),TEXT("jump_start"),TEXT("land"),TEXT("work"),TEXT("browse"),TEXT("kneel"),TEXT("drink"),TEXT("roll"),TEXT("sit"),TEXT("sit_talk"),TEXT("stagger"),TEXT("sit_down"),TEXT("stand_up"),TEXT("hang"),TEXT("mantle"),TEXT("leap"),TEXT("fall"),TEXT("land_deep"),TEXT("down_forward"),TEXT("wall_climb")};
    USkeleton* Skeleton=nullptr;
    TArray<TObjectPtr<USkeletalMesh>> Meshes;
    TArray<TObjectPtr<UAnimSequence>> Animations;
    // The Quaternius Renaissance pack replaces the procedural social pack whenever it was cooked into the build.
    const bool bRenaissance=bExpanded&&FPackageName::DoesPackageExist(TEXT("/Game/Maskyr/Characters/GeneratedRenaissanceV1/noble/SK_noble"));
    const TCHAR* Pack=bRenaissance?TEXT("GeneratedRenaissanceV1"):bExpanded?TEXT("GeneratedSocialV2"):TEXT("GeneratedAlpha");
    for(int32 I=0;I<(bExpanded?8:4);++I)
    {
        const TCHAR* Name=Names[I];
        const FString Path=FString::Printf(TEXT("/Game/Maskyr/Characters/%s/%s/SK_%s.SK_%s"),Pack,Name,Name,Name);
        auto* Mesh=LoadObject<USkeletalMesh>(nullptr,*Path);
        if(!Mesh||!Mesh->GetSkeleton()||Mesh->GetRefSkeleton().GetNum()<21||
           (Skeleton&&Skeleton!=Mesh->GetSkeleton()))return false;
        const double Height=Mesh->GetBounds().BoxExtent.Z*2;
        if(!FMath::IsFinite(Height)||Height<160||Height>220)return false;
        Skeleton=Mesh->GetSkeleton();Meshes.Add(Mesh);
    }
    // Townsfolk with a fixed role have looks of their own; a pack without them lends a player look.
    const TCHAR* RoleNames[]={TEXT("keeper"),TEXT("shopwoman"),TEXT("lord"),TEXT("guard"),TEXT("preacher")};
    TArray<TObjectPtr<USkeletalMesh>> Roles;
    for(int32 I=0;I<MaskyrLooks::Roles;++I)
    {
        const TCHAR* Name=RoleNames[I];
        USkeletalMesh* Mesh=Meshes[MaskyrLooks::Borrow(MaskyrLooks::FirstRole+I,Meshes.Num())];
        if(bRenaissance&&FPackageName::DoesPackageExist(FString::Printf(TEXT("/Game/Maskyr/Characters/%s/%s/SK_%s"),Pack,Name,Name)))
        {
            Mesh=LoadObject<USkeletalMesh>(nullptr,*FString::Printf(TEXT("/Game/Maskyr/Characters/%s/%s/SK_%s.SK_%s"),Pack,Name,Name,Name));
            if(!Mesh||Mesh->GetSkeleton()!=Skeleton||Mesh->GetRefSkeleton().GetNum()<21)return false;
            const double Height=Mesh->GetBounds().BoxExtent.Z*2;
            if(!FMath::IsFinite(Height)||Height<160||Height>220)return false;
        }
        Roles.Add(Mesh);
    }
    // The clips before the climbing ones (#358); a pack built without those plays the older moves
    // until graphics are rebuilt.
    constexpr int32 Older=25;
    for(int32 I=0;I<(bRenaissance?32:bExpanded?13:11);++I)
    {
        const TCHAR* Name=Clips[I];
        const FString Path=FString::Printf(TEXT("/Game/Maskyr/Animations/%s/A_%s.A_%s"),Pack,Name,Name);
        if(I>=Older&&!FPackageName::DoesPackageExist(FString::Printf(TEXT("/Game/Maskyr/Animations/%s/A_%s"),Pack,Name)))break;
        auto* Clip=LoadObject<UAnimSequence>(nullptr,*Path);
        if(!Clip||Clip->GetSkeleton()!=Skeleton||Clip->GetPlayLength()<=0||Clip->GetPlayLength()>30)return false;
        Animations.Add(Clip);
    }
    const bool bAllMoves=Animations.Num()==32;
    if(bRenaissance)
    {
        if(!bAllMoves)Animations.SetNum(Older);
        // Lying in bed holds the first frame of getting up from the floor.
        const TObjectPtr<UAnimSequence> Rising=Animations[static_cast<int32>(EMaskyrSkeletalClip::Respawn)];
        Animations.Insert(Rising,static_cast<int32>(EMaskyrSkeletalClip::Lie));
    }
    SkinnedMeshes=MoveTemp(Meshes);RoleMeshes=MoveTemp(Roles);SkinnedClips=MoveTemp(Animations);bSkinned=true;bRenaissancePack=bRenaissance;bMoves=bAllMoves;return true;
}
void AMaskyrStudyStage::UpdateFootGround(int32 Id,USkeletalMeshComponent* Component,const FTransform& AtFeet,float Speed,
    UMaskyrBlendAnimInstance* Blend)
{
    UWorld* Scene=GetWorld();
    if(!Scene||!Component||!Blend){if(Blend)Blend->SetFootGround(0,0,0);return;}
    auto& Sample=FootSamples.FindOrAdd(Id);
    const double Now=FPlatformTime::Seconds();
    const FVector Origin=AtFeet.GetLocation();
    // Sample at most 12.5 times per second, less often at rest.
    // A teleport invalidates the previous sample immediately.
    const double Interval=FMath::IsFinite(Speed)&&Speed<.1f?.25:.08;
    if(Sample.LastTime<0.||Now-Sample.LastTime>=Interval||FVector::DistSquared(Origin,Sample.Origin)>10000.)
    {
        Sample.Mask=0;Sample.LastTime=Now;Sample.Origin=Origin;
        const FName Feet[2]={TEXT("foot_l"),TEXT("foot_r")};
        FCollisionQueryParams Params(SCENE_QUERY_STAT(MaskyrFootGround),false,this);
        const FCollisionObjectQueryParams Objects(ECC_WorldStatic);
        for(int32 Side=0;Side<2;++Side)
        {
            if(Component->GetBoneIndex(Feet[Side])==INDEX_NONE)continue;
            const FVector Foot=Component->GetSocketTransform(Feet[Side],RTS_World).GetLocation();
            if(Foot.ContainsNaN())continue;
            FHitResult Hit;
            if(Scene->LineTraceSingleByObjectType(Hit,Foot+FVector(0,0,30),Foot-FVector(0,0,50),Objects,Params)&&
               Hit.ImpactNormal.Z>=.8&&Foot.Z-Hit.ImpactPoint.Z>=-18.&&Foot.Z-Hit.ImpactPoint.Z<=35.)
            {
                Sample.WorldZ[Side]=Hit.ImpactPoint.Z;
                Sample.WorldNormal[Side]=Hit.ImpactNormal;
                Sample.Mask|=1<<Side;
            }
        }
    }
    float Ground[2]={0.f,0.f};
    FVector Normals[2]={FVector::UpVector,FVector::UpVector};
    for(int32 Side=0;Side<2;++Side)if(Sample.Mask&(1<<Side))
    {
        Ground[Side]=static_cast<float>(AtFeet.InverseTransformPosition(
            FVector(Origin.X,Origin.Y,Sample.WorldZ[Side])).Z);
        Normals[Side]=AtFeet.InverseTransformVectorNoScale(Sample.WorldNormal[Side]).GetSafeNormal();
    }
    Blend->SetFootGround(Ground[0],Ground[1],Sample.Mask,Normals[0],Normals[1]);
}
bool AMaskyrStudyStage::AddSkinnedBody(int32 Id,int32 Appearance,const FString& Motion,float Speed,bool bWindup,bool bStaggered,bool bRunning,const FTransform& World,bool bConversing,float StrikePhase,bool bDown,float LookYaw,float Speaker,const FQuat& TorsoLean,const FMaskyrHandTargets& Hands,float ClimbRate,MaskyrActivity::Kind Activity,float ActivityPhase,const FMaskyrLimbTargets& Limbs,float MantlePhase)
{
    const auto& Wardrobe=MaskyrLooks::IsRole(Appearance)?RoleMeshes:SkinnedMeshes;
    const int32 Member=MaskyrLooks::IsRole(Appearance)?Appearance-MaskyrLooks::FirstRole:Appearance;
    if(!bSkinned||Id<=0||!Wardrobe.IsValidIndex(Member)||World.ContainsNaN()||SeenBodies.Contains(Id))return false;
    auto* Found=SkinnedBodies.Find(Id);
    USkeletalMeshComponent* C=Found?Found->Get():nullptr;
    if(!C)
    {
        // Explicit vertical alpha roster only. Fail rather than silently switch styles.
        if(SkinnedBodies.Num()>=308)return false;
        C=NewObject<USkeletalMeshComponent>(this);
        if(!C)return false;
        AddInstanceComponent(C);C->SetupAttachment(GetRootComponent());
        C->SetMobility(EComponentMobility::Movable);C->SetSkeletalMeshAsset(Wardrobe[Member]);
        C->SetCollisionEnabled(ECollisionEnabled::NoCollision);C->SetGenerateOverlapEvents(false);
        C->SetCanEverAffectNavigation(false);
        // The piazza holds 151 people: bodies out of sight keep no pose, distant ones update less often.
        C->VisibilityBasedAnimTickOption=EVisibilityBasedAnimTickOption::OnlyTickPoseWhenRendered;
        C->bEnableUpdateRateOptimizations=true;
        // The custom instance cross-fades clips; a single-node instance would pop on every state change.
        C->SetAnimationMode(EAnimationMode::AnimationBlueprint);C->SetAnimInstanceClass(UMaskyrBlendAnimInstance::StaticClass());
        C->RegisterComponent();
        SkinnedBodies.Add(Id,C);SkinAppearance.Add(Id,Appearance);
    }
    if(SkinAppearance.FindRef(Id)!=Appearance)return false;
    SeenBodies.Add(Id);
    C->SetVisibility(true);C->SetComponentTickEnabled(true);
    FTransform AtFeet=World;AtFeet.AddToTranslation(FVector(0,0,-100));C->SetWorldTransform(AtFeet);
    const bool bTimedStrike=bRunning&&FMath::IsFinite(StrikePhase)&&StrikePhase>=0&&StrikePhase<=1;
    auto Clip=bDown?(bMoves&&Motion==TEXT("fall_forward")?EMaskyrSkeletalClip::DownForward:EMaskyrSkeletalClip::Down):
        FMaskyrSkeletalPose::Select(Motion,Speed,bWindup||bTimedStrike,bStaggered,bConversing&&SkinnedClips.Num()>=13,bMoves);
    // The Renaissance pack blends walk and jog by ground speed, so Run is just a faster Walk.
    bool bLocomotion=bRenaissancePack&&bRunning&&Motion==TEXT("grounded")&&
        (Clip==EMaskyrSkeletalClip::Idle||Clip==EMaskyrSkeletalClip::Walk||Clip==EMaskyrSkeletalClip::Run);
    if(bLocomotion)Clip=EMaskyrSkeletalClip::Walk;
    float StartOverride=-1.f;
    const bool AirEnabled=bRenaissancePack&&SkinnedClips.Num()>=20&&bRunning&&!bDown&&!bWindup&&!bStaggered&&!bTimedStrike;
    const FMaskyrAirSample Air=AirMotion.FindOrAdd(Id).Update(Motion,Clip,Speed,FPlatformTime::Seconds(),AirEnabled,AtFeet.GetLocation().Z*.01,bMoves);
    Clip=Air.Clip;
    if(Clip==EMaskyrSkeletalClip::Roll||Clip==EMaskyrSkeletalClip::Leap||Clip==EMaskyrSkeletalClip::LandDeep)bLocomotion=false;
    // Only the full pack has the stumble, the seat moves and the bed, the last one added.
    const bool bFullPack=SkinnedClips.Num()>static_cast<int32>(EMaskyrSkeletalClip::Lie);
    // A parry is a stumble; a stun is a fall, a spell on the ground and a rise, each played once.
    float StunPhase=-1.f;
    const double StunSince=Stuns.FindOrAdd(Id).Since(bStaggered&&!bDown,FPlatformTime::Seconds());
    if(StunSince>=0.&&bFullPack)
    {
        using namespace MaskyrPresentationMath::BodyMotion;
        const StunPose Pose=StunAt(StunSince);
        Clip=Pose.Stage==Stunned::Stagger?EMaskyrSkeletalClip::Stagger:
            Pose.Stage==Stunned::Fall?EMaskyrSkeletalClip::Stun:EMaskyrSkeletalClip::Respawn;
        StunPhase=static_cast<float>(Pose.Phase);
    }
    // A still body at a piece of furniture uses it.
    const bool bBusy=Activity!=MaskyrActivity::Kind::None&&SkinnedClips.Num()>=19&&AirEnabled&&Air.LandingWeight<=0.f&&Speed<=.15f&&
        (Clip==EMaskyrSkeletalClip::Idle||Clip==EMaskyrSkeletalClip::Walk||Clip==EMaskyrSkeletalClip::TalkIdle);
    const bool bSitting=bBusy&&Activity==MaskyrActivity::Kind::Sit&&bFullPack;
    const bool bLying=bBusy&&Activity==MaskyrActivity::Kind::Sleep&&bFullPack;
    const bool bResting=Activity==MaskyrActivity::Kind::Sit||Activity==MaskyrActivity::Kind::Sleep;
    if(bSitting)
    {
        // On a seat bConversing says it is this one's turn to talk.
        Clip=bConversing?EMaskyrSkeletalClip::SitTalk:EMaskyrSkeletalClip::Sit;
        bLocomotion=false;
    }
    else if(bLying)
    {
        Clip=EMaskyrSkeletalClip::Lie;
        bLocomotion=false;
    }
    else if(bBusy&&!bResting)
    {
        Clip=static_cast<EMaskyrSkeletalClip>(static_cast<int32>(EMaskyrSkeletalClip::Work)+static_cast<int32>(Activity)-1);
        bLocomotion=false;
    }
    // Getting onto a seat and off it are played once; anything else takes a body off it at once.
    float SeatPhase=-1.f;
    auto& Chair=Chairs.FindOrAdd(Id);
    const bool bAfoot=Clip==EMaskyrSkeletalClip::Idle||Clip==EMaskyrSkeletalClip::Walk||Clip==EMaskyrSkeletalClip::Run||
        Clip==EMaskyrSkeletalClip::TalkIdle||Clip==EMaskyrSkeletalClip::TalkWalk||Clip==EMaskyrSkeletalClip::Sit||Clip==EMaskyrSkeletalClip::SitTalk;
    if(!bFullPack||!AirEnabled||!bAfoot)Chair.Leave();
    else
    {
        using namespace MaskyrPresentationMath::BodyMotion;
        const SeatPose Pose=Chair.Step(bSitting,Speed<=.15f,FPlatformTime::Seconds());
        if(Pose.Stage==Seating::Down||Pose.Stage==Seating::Up)
        {
            Clip=Pose.Stage==Seating::Down?EMaskyrSkeletalClip::SitDown:EMaskyrSkeletalClip::StandUp;
            SeatPhase=static_cast<float>(Pose.Phase);bLocomotion=false;
        }
    }
    // The authored takeoff starts with a crouch, but the body leaves the ground at once: begin at the push-off.
    if(Clip==EMaskyrSkeletalClip::JumpStart)StartOverride=.08f;
    // A held pose of another clip: the running leap or a landing.
    const bool bScrubAir=AirEnabled&&Air.JumpPhase>=0.f&&(Clip==EMaskyrSkeletalClip::Jump||Clip==EMaskyrSkeletalClip::Run||
        Clip==EMaskyrSkeletalClip::Roll||Clip==EMaskyrSkeletalClip::Leap||Clip==EMaskyrSkeletalClip::LandDeep);
    auto* Blend=Cast<UMaskyrBlendAnimInstance>(C->GetAnimInstance());
    if(!Blend)return false;
    const auto* Old=Playing.Find(Id);
    if(!Old||*Old!=Clip)
    {
        float Phase=FMaskyrSkeletalPose::InitialPhase(Id);
        if(Old&&FMaskyrSkeletalPose::PreservePhase(*Old,Clip))Phase=FMath::Clamp(Blend->GetNormalized(),0.f,.999f);
        const bool bStartsAtRest=Clip==EMaskyrSkeletalClip::Stun||Clip==EMaskyrSkeletalClip::Climb||!FMaskyrSkeletalPose::Loops(Clip);
        Blend->Play(SkinnedClips[static_cast<int32>(Clip)].Get(),FMaskyrSkeletalPose::Loops(Clip),StartOverride>=0.f?StartOverride:bStartsAtRest?0.f:Phase,
            !Old?0.f:bScrubAir&&Clip==EMaskyrSkeletalClip::Run?.12f:FMaskyrSkeletalPose::BlendSeconds(*Old,Clip));
        Playing.Add(Id,Clip);
    }
    if(!bDown&&(Clip==EMaskyrSkeletalClip::Strike||Clip==EMaskyrSkeletalClip::Parry||Motion==TEXT("plunge"))&&
       C->DoesSocketExist(TEXT("hand_r")))
    {
        // Short blade held in the right hand, drawn through the batched metal boxes: identical for every body.
        const FTransform Hand=C->GetSocketTransform(TEXT("hand_r"),RTS_World);
        const FQuat Along=Hand.GetRotation();
        // Dagger: 26 cm of blade held forward from the fist.
        const FVector Grip=Hand.GetLocation()+Along.RotateVector(FVector(BladeAxis*17.f,0,0));
        const int32 Index=static_cast<int32>(EMaskyrStudyShape::Box)*static_cast<int32>(EMaskyrStudyTone::Count)+static_cast<int32>(EMaskyrStudyTone::Metal);
        const int32 Guard=static_cast<int32>(EMaskyrStudyShape::Box)*static_cast<int32>(EMaskyrStudyTone::Count)+static_cast<int32>(EMaskyrStudyTone::Leather);
        if(!Grip.ContainsNaN()&&!Along.ContainsNaN())
        {
            Pending[Index].Add(FTransform(Along,Grip,FVector(.26f,.02f,.04f)));
            Pending[Guard].Add(FTransform(Along,Hand.GetLocation()+Along.RotateVector(FVector(BladeAxis*-2.f,0,0)),FVector(.01f,.045f,.07f)));
        }
    }
    if(bLocomotion&&bRunning)Blend->SetLocomotion(SkinnedClips[static_cast<int32>(EMaskyrSkeletalClip::Run)].Get(),SkinnedClips[static_cast<int32>(EMaskyrSkeletalClip::Idle)].Get(),Speed);
    else Blend->ClearLocomotion();
    if(Air.LandingWeight>0.f)
        Blend->SetLanding(SkinnedClips[static_cast<int32>(EMaskyrSkeletalClip::Land)].Get(),Air.LandingPhase,Air.LandingWeight);
    else Blend->SetLanding(nullptr,0.f,0.f);
    Blend->SetLookYaw(LookYaw);
    Blend->SetTorsoLean(TorsoLean);
    for(int32 Side=0;Side<2;++Side)
        Blend->SetHandContact(Side,AtFeet.InverseTransformPosition(Hands.World[Side]),bRunning&&!bDown?Hands.Weight[Side]:0.f);
    if(bLocomotion)UpdateFootGround(Id,C,AtFeet,Speed,Blend);
    else {FootSamples.Remove(Id);Blend->SetFootGround(0,0,0);}
    Blend->SetSpeakerGesture(Speaker);
    FMaskyrLimbTargets Local;
    for(int32 I=0;I<4;++I)
    {
        Local.Weight[I]=bRunning&&!bDown?Limbs.Weight[I]:0.f;
        if(Local.Weight[I]>0.f)Local.Target[I]=AtFeet.InverseTransformPosition(Limbs.Target[I]);
    }
    Blend->SetLimbs(Local);
    if(StunPhase>=0.f)Blend->Scrub(StunPhase);
    else if(SeatPhase>=0.f)Blend->Scrub(SeatPhase);
    else if(bScrubAir)Blend->Scrub(Air.JumpPhase);
    // Stepping over an edge plays the clamber once at the pace of the route, and climbing
    // steps with the height, so the body moves with its hands.
    else if((Clip==EMaskyrSkeletalClip::Climb||Clip==EMaskyrSkeletalClip::WallClimb||Clip==EMaskyrSkeletalClip::Mantle)&&FMath::IsFinite(MantlePhase)&&MantlePhase>=0.f)
        Blend->Scrub(FMath::Min(MantlePhase,.999f));
    else if(bLying)Blend->Scrub(0.f);
    else if(bBusy&&!bResting)Blend->Scrub(ActivityPhase);
    else if(bTimedStrike&&Clip==EMaskyrSkeletalClip::Strike)Blend->Scrub(bRenaissancePack?FMaskyrSkeletalPose::StrikeWarp(StrikePhase):StrikePhase);
    else
    {
        Blend->Release();
        const float Rate=bRenaissancePack&&Clip==EMaskyrSkeletalClip::Climb&&FMath::IsFinite(ClimbRate)&&ClimbRate>=0.f?
            ClimbRate:FMaskyrSkeletalPose::Rate(Clip,Speed,bRenaissancePack);
        Blend->SetRate(bRunning?Rate:0.f);
    }
    return true;
}
double AMaskyrStudyStage::GaitPhase(int32 Id) const
{
    const auto* Clip=Playing.Find(Id);
    const auto* Body=SkinnedBodies.Find(Id);
    if(!bRenaissancePack||!Clip||*Clip!=EMaskyrSkeletalClip::Walk||!Body||!IsValid(Body->Get())||!Body->Get()->WasRecentlyRendered(.2f))return -1.;
    const auto* Blend=Cast<UMaskyrBlendAnimInstance>(Body->Get()->GetAnimInstance());
    return Blend?Blend->GetNormalized():-1.;
}
void AMaskyrStudyStage::ResetMatchBodies()
{
    for(auto& Pair:SkinnedBodies)if(IsValid(Pair.Value.Get()))Pair.Value->DestroyComponent();
    SkinnedBodies.Reset();SkinAppearance.Reset();Playing.Reset();AirMotion.Reset();Stuns.Reset();Chairs.Reset();FootSamples.Reset();
    BeginBodies();EndBodies();
}
void AMaskyrStudyStage::BeginBodies()
{for(auto& Group:Pending)Group.Reset();SeenBodies.Reset();}
void AMaskyrStudyStage::AddBody(int32 Appearance,const FMaskyrGaitPose& Pose,bool Detail,const FTransform& World)
{
    FMaskyrArtStudy::Avatar(Appearance,Pose,Detail,Scratch);
    for(const auto& P:Scratch)Pending[Key(P)].Add(P.Transform*World);
}
void AMaskyrStudyStage::AddDust(const TArray<FTransform>& Motes)
{
    if(!InitMaterials()||!bSmokeMaterial)return;
    const int32 Index=static_cast<int32>(EMaskyrStudyShape::Sphere)*static_cast<int32>(EMaskyrStudyTone::Count)
        +static_cast<int32>(EMaskyrStudyTone::Dust);
    for(int32 I=0;I<FMath::Min(24,Motes.Num());++I)
        if(!Motes[I].ContainsNaN())Pending[Index].Add(Motes[I]);
}
void AMaskyrStudyStage::AddEffect(const TArray<FTransform>& Pieces,bool bCubes)
{
    if(!InitMaterials()||!bSmokeMaterial)return;
    // The slash is opaque pale metal tapered to nothing; the translucent dust batch is too faint for a blade streak.
    const int32 Shape=bCubes?static_cast<int32>(EMaskyrStudyShape::Box):static_cast<int32>(EMaskyrStudyShape::Sphere);
    const int32 Index=Shape*static_cast<int32>(EMaskyrStudyTone::Count)+static_cast<int32>(bCubes?EMaskyrStudyTone::Metal:EMaskyrStudyTone::Dust);
    for(int32 I=0;I<FMath::Min(48,Pieces.Num());++I)
        if(!Pieces[I].ContainsNaN())Pending[Index].Add(Pieces[I]);
}
void AMaskyrStudyStage::AddPart(const FMaskyrStudyPart& Part)
{
    if(!InitMaterials()||Part.Transform.ContainsNaN())return;
    auto& Group=Pending[Key(Part)];
    if(Group.Num()<2048)Group.Add(Part.Transform);
}
void AMaskyrStudyStage::AddSmoke(int32 Id,const FVector& Center,double LogicalSeconds)
{
    // Bounded translucent procedural wisps. Never create opaque substitutes
    // if the generated smoke material is missing. Ownerless public effect ID.
    if(!InitMaterials()||!bSmokeMaterial)return;
    const int32 Index=static_cast<int32>(EMaskyrStudyShape::Sphere)*static_cast<int32>(EMaskyrStudyTone::Count)
        +static_cast<int32>(EMaskyrStudyTone::Smoke);
    for(int32 I=0;I<12;++I)
    {
        const double A=I*(2*PI/12)+Id*.37+LogicalSeconds*.35;
        const double R=95+(I%3)*39;
        const double H=60+(I%4)*28+15*FMath::Sin(LogicalSeconds*1.1+I);
        const FVector P=Center+FVector(FMath::Cos(A)*R,FMath::Sin(A)*R,H);
        Pending[Index].Add(FTransform(FRotator::ZeroRotator,P,FVector(1.7,1.7,1.4)));
    }
}
bool AMaskyrStudyStage::EndBodies()
{
    for(auto& Pair:SkinnedBodies)if(!SeenBodies.Contains(Pair.Key))
    {
        Pair.Value->SetVisibility(false);Pair.Value->SetComponentTickEnabled(false);Playing.Remove(Pair.Key);AirMotion.Remove(Pair.Key);Stuns.Remove(Pair.Key);Chairs.Remove(Pair.Key);FootSamples.Remove(Pair.Key);
    }
    for(int32 I=0;I<BatchCount;++I)if(!Fill(BodyBatches,I,Pending[I]))return false;
    return true;
}
void AMaskyrStudyStage::BeginPlay()
{
    Super::BeginPlay();
    if(!bReview)return;
    if(!BuildMap(true)){UE_LOG(LogTemp,Error,TEXT("Maskyr study map build failed"));return;}
    BeginBodies();
    FMaskyrGait Gait;
    if(bReviewCrowd)
    {
        // Deterministic crowd arrangement for screenshots only; no gameplay authority.
        int32 Count=0;
        for(int32 I=0;I<132&&Count<100;++I)
        {
            const double X=-750+(I%12)*130,Y=-620+(I/12)*124;
            if(FMath::Abs(X)<180&&FMath::Abs(Y)<180)continue;
            Gait.Phase=(Count%8)/8.0;
            AddBody(Count%4,Gait.Sample(Count+1,1.3f,1),true,FTransform(FRotator(0,Count*37%360,0),FVector(X,Y,100)));
            ++Count;
        }
        AddSmoke(1,FVector(420,300,0),2.0);
    }
    else for(int32 I=0;I<4;++I)
    {
        Gait.Phase=I*.125;
        AddBody(I,Gait.Sample(I+1,I==0?0:1.6f,1),true,
            FTransform(FRotator(0,-90,0),FVector(-350+I*235,-400,100)));
    }
    if(!EndBodies())UE_LOG(LogTemp,Error,TEXT("Maskyr study body build failed"));
}

int32 AMaskyrStudyStage::InstanceCount() const
{
    int32 Count=0;
    for(const auto& C:StaticBatches)if(C)Count+=C->GetInstanceCount();
    for(const auto& C:BodyBatches)if(C)Count+=C->GetInstanceCount();
    return Count;
}
int32 AMaskyrStudyStage::ActiveBatches() const
{
    int32 Count=0;
    for(const auto& C:StaticBatches)if(C&&C->GetInstanceCount()>0)++Count;
    for(const auto& C:BodyBatches)if(C&&C->GetInstanceCount()>0)++Count;
    return Count;
}
