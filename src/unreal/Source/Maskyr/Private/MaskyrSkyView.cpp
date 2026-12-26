#include "MaskyrPracticeView.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Components/SkyLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/SkyLight.h"
#include "Engine/StaticMesh.h"
#include "Engine/StaticMeshActor.h"
#include "Engine/World.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"

// The dome that carries clouds, stars and moon. A game built without its material keeps the plain sky.
AActor* AMaskyrPracticeView::SpawnSkyDome()
{
    auto* Material=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrSky.M_MaskyrSky"),nullptr,LOAD_NoWarn|LOAD_Quiet);
    auto* Sphere=LoadObject<UStaticMesh>(nullptr,TEXT("/Engine/BasicShapes/Sphere.Sphere"));
    if(!Material||!Sphere)return nullptr;
    auto* Dome=GetWorld()->SpawnActor<AStaticMeshActor>();
    if(!Dome)return nullptr;
    auto* Mesh=Dome->GetStaticMeshComponent();
    Mesh->SetMobility(EComponentMobility::Movable);
    Mesh->SetStaticMesh(Sphere);
    Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    Mesh->SetCastShadow(false);
    // Behind every other see-through thing, a kilometre out.
    Mesh->SetTranslucentSortPriority(-100);
    Dome->SetActorScale3D(FVector(2000));
    auto* Paint=UMaterialInstanceDynamic::Create(Material,this);
    Mesh->SetMaterial(0,Paint);
    SkyPaint=Paint;
    return Dome;
}

// A match is a day. Its clock is the server's, so every player sees the same sky; Home and the
// menus rest in the golden afternoon.
void AMaskyrPracticeView::UpdateSky()
{
    if(!SunLight.IsValid()||!SkyFill.IsValid())return;
    const int32 Clock=bVertical&&!bInMenu&&VerticalLatest.IsSet()?VerticalLatest->Tick:MaskyrDaylight::GoldenTick;
    // Moving the sun redraws every shadow, so it moves a few times a second rather than every frame.
    if(Clock/8==SkyStep)return;
    SkyStep=Clock/8;
    SkyNow=MaskyrDaylight::At(Clock);
    const FRotator Aim(SkyNow.Pitch,SkyNow.Yaw,0);
    SunLight->SetActorRotation(Aim);
    auto* Sun=SunLight->GetLightComponent();
    Sun->SetIntensity(SkyNow.Intensity);
    Sun->SetLightColor(FLinearColor(SkyNow.Red,SkyNow.Green,SkyNow.Blue));
    auto* Ambient=SkyFill->GetLightComponent();
    Ambient->SetIntensity(SkyNow.Fill);
    Ambient->SetLightColor(FLinearColor(SkyNow.FillRed,SkyNow.FillGreen,SkyNow.FillBlue));
    if(Haze.IsValid())Haze->SetFogInscatteringColor(FLinearColor(SkyNow.Fog[0],SkyNow.Fog[1],SkyNow.Fog[2]));
    if(!SkyPaint.IsValid())return;
    // The one light is the moon after dusk, so both point where it comes from.
    const FLinearColor Toward(-Aim.Vector());
    SkyPaint->SetVectorParameterValue(TEXT("SunDir"),Toward);
    SkyPaint->SetVectorParameterValue(TEXT("MoonDir"),Toward);
    SkyPaint->SetVectorParameterValue(TEXT("CloudLit"),FLinearColor(SkyNow.CloudLit[0],SkyNow.CloudLit[1],SkyNow.CloudLit[2]));
    SkyPaint->SetVectorParameterValue(TEXT("CloudShade"),FLinearColor(SkyNow.CloudShade[0],SkyNow.CloudShade[1],SkyNow.CloudShade[2]));
    SkyPaint->SetScalarParameterValue(TEXT("Night"),SkyNow.Night);
    SkyPaint->SetScalarParameterValue(TEXT("MoonShow"),SkyNow.MoonShow);
    // Fewer clouds after dark, to leave room for the stars.
    SkyPaint->SetScalarParameterValue(TEXT("Cloudiness"),MaskyrDaylight::Between(.42f,.28f,SkyNow.Night));
}
