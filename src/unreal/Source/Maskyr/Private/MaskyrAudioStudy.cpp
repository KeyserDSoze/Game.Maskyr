#include "MaskyrAudioStudy.h"
#include "MaskyrCityLines.h"
#include "Components/AudioComponent.h"
#include "Sound/SoundBase.h"
#include "Sound/SoundAttenuation.h"
#include "Kismet/GameplayStatics.h"

bool FMaskyrStepCadence::Advance(double Cm)
{
    if(!FMath::IsFinite(Cm)||Cm<0||Cm>150){Reset();return false;}
    Distance+=Cm;
    if(Distance<80)return false;
    Distance=FMath::Fmod(Distance,80.0);return true;
}
void FMaskyrAudioStudy::Select(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests,int32 Limit)
{
    Requests.RemoveAll([&](const FMaskyrStepRequest& R)
        {return R.Id<=0||R.Position.ContainsNaN()||FVector::DistSquared(Listener,R.Position)>1600.0*1600.0;});
    Requests.Sort([&](const FMaskyrStepRequest& A,const FMaskyrStepRequest& B)
    {
        const double DA=FVector::DistSquared(Listener,A.Position),DB=FVector::DistSquared(Listener,B.Position);
        return DA==DB?A.Id<B.Id:DA<DB;
    });
    Requests.SetNum(FMath::Min(Requests.Num(),FMath::Clamp(Limit,0,12)));
}
void FMaskyrAudioStudy::SelectConversation(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests,int32 Limit)
{
    Requests.RemoveAll([&](const FMaskyrStepRequest& R){return FVector::DistSquared(Listener,R.Position)>600.0*600.0;});
    Select(Listener,Requests,FMath::Clamp(Limit,0,4));
}
// A file of the player's own, imported from the audio folder, comes before the synthetic study.
USoundBase* AMaskyrAudioScene::Sound(const FString& Name)
{
    if(const auto* Known=Library.Find(Name))return Known->Get();
    USoundBase* Found=nullptr;
    const TCHAR* Folders[]={TEXT("/Game/Generated/Audio/User"),TEXT("/Game/Generated/Audio")};
    for(const TCHAR* Folder:Folders)
        if(!Found)Found=LoadObject<USoundBase>(nullptr,*FString::Printf(TEXT("%s/%s.%s"),Folder,*Name,*Name),nullptr,LOAD_NoWarn|LOAD_Quiet);
    Library.Add(Name,Found);
    return Found;
}
void AMaskyrAudioScene::Configure(bool bCourtyard,bool bSocial)
{
    if(bConfigured)return;
    bConfigured=true;
    Attenuation=NewObject<USoundAttenuation>(this);
    auto& Settings=Attenuation->Attenuation;
    Settings.bAttenuate=true;Settings.bSpatialize=true;
    Settings.AttenuationShapeExtents=FVector(200,0,0);
    Settings.FalloffDistance=1600;
    Stage=NewObject<USoundAttenuation>(this);
    Stage->Attenuation=Settings;
    Stage->Attenuation.AttenuationShapeExtents=FVector(500,0,0);
    Stage->Attenuation.FalloffDistance=2500;
    for(int32 I=0;I<3;++I)
        if(auto* S=Sound(FString::Printf(TEXT("Step%d"),I)))Steps.Add(S);
    if(bSocial)for(int32 I=0;I<3;++I)
        if(auto* S=Sound(FString::Printf(TEXT("Talk%d"),I)))Talk.Add(S);
    if(bSocial)
    {
        const TCHAR* Names[]={TEXT("CueThreat"),TEXT("CueGain"),TEXT("CueLoss"),TEXT("CueSwing")};
        for(const TCHAR* Name:Names)
            Cues.Add(Sound(Name));
    }
    auto Bed=[&](const TCHAR* Name,const FVector& P,float Gain)
    {
        auto* S=Sound(Name);
        if(S)if(auto* A=UGameplayStatics::SpawnSoundAtLocation(this,S,P,FRotator::ZeroRotator,Gain,1,0,Attenuation))
            Beds.Add(A);
    };
    Bed(TEXT("Wind"),FVector(0,0,900),.35f);
    if(bCourtyard)
    {
        Bed(TEXT("Water"),FVector(0,0,120),.45f);
        Bed(TEXT("Market"),FVector(-450,-700,110),.25f);
        Bed(TEXT("Market"),FVector(450,700,110),.25f);
    }
    else if(bSocial)
    {
        Bed(TEXT("Market"),FVector(-1000,-1000,120),.18f);
        Bed(TEXT("Market"),FVector(1000,-1000,120),.18f);
    }
}
void AMaskyrAudioScene::PlaySteps(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests)
{
    Voices.RemoveAll([](const TWeakObjectPtr<UAudioComponent>& A){return !A.IsValid()||!A->IsPlaying();});
    FMaskyrAudioStudy::Select(Listener,Requests,12-Voices.Num());
    if(Steps.IsEmpty()||!Attenuation)return;
    for(const auto& R:Requests)
    {
        auto* S=Steps[Sequence++%Steps.Num()].Get();
        if(auto* A=UGameplayStatics::SpawnSoundAtLocation(this,S,R.Position,FRotator::ZeroRotator,.45f,1,0,Attenuation))
            Voices.Add(A);
    }
}
void AMaskyrAudioScene::PlayConversations(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests)
{
    TalkVoices.RemoveAll([](const TWeakObjectPtr<UAudioComponent>& A){return !A.IsValid()||!A->IsPlaying();});
    FMaskyrAudioStudy::SelectConversation(Listener,Requests,4-TalkVoices.Num());
    if(Talk.IsEmpty()||!Attenuation)return;
    for(const auto& R:Requests)
    {
        auto* S=Talk[R.Id%Talk.Num()].Get();
        if(auto* A=UGameplayStatics::SpawnSoundAtLocation(this,S,R.Position,FRotator::ZeroRotator,.18f,1,0,Attenuation))
            TalkVoices.Add(A);
    }
}
void AMaskyrAudioScene::PlayOwnCue(int32 Index)
{
    if(Index<0||Index>2||!Cues.IsValidIndex(Index)||!Cues[Index])return;
    CueVoices.RemoveAll([](const TWeakObjectPtr<UAudioComponent>& A){return !A.IsValid()||!A->IsPlaying();});
    if(CueVoices.Num()>=2)return;
    if(auto* A=UGameplayStatics::SpawnSound2D(this,Cues[Index].Get(),.34f))CueVoices.Add(A);
}
void AMaskyrAudioScene::PlaySwings(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests)
{
    if(!Cues.IsValidIndex(3)||!Cues[3]||!Attenuation)return;
    SwingVoices.RemoveAll([](const TWeakObjectPtr<UAudioComponent>& A){return !A.IsValid()||!A->IsPlaying();});
    FMaskyrAudioStudy::SelectConversation(Listener,Requests,4-SwingVoices.Num());
    for(const auto& R:Requests)
        if(auto* A=UGameplayStatics::SpawnSoundAtLocation(this,Cues[3].Get(),R.Position,FRotator::ZeroRotator,.4f,1,0,Attenuation))
            SwingVoices.Add(A);
}
void AMaskyrAudioScene::PlayCity(const FString& Kind,int32 Since,int32 Line,int32 Now,const FVector& Listener,const FVector& At,bool bItalian)
{
    if(!SquareMusic.IsValid())
        if(auto* S=Sound(TEXT("music_square")))SquareMusic=UGameplayStatics::SpawnSound2D(this,S,.22f);
    if(Kind!=EventKind)
    {
        EventKind=Kind;
        if(EventMusic.IsValid())EventMusic->FadeOut(2.f,0.f);
        EventMusic=nullptr;
        if(!Kind.IsEmpty())
            if(auto* S=Sound(TEXT("music_")+Kind))
                // Evening is everywhere; everything else has its place in the quarter.
                EventMusic=Kind==TEXT("dusk")?UGameplayStatics::SpawnSound2D(this,S,.35f):
                    UGameplayStatics::SpawnSoundAtLocation(this,S,At,FRotator::ZeroRotator,.6f,1,0,Stage);
    }
    if(Kind.IsEmpty()||Line<0)return;
    const int32 Age=Now-Since,Window=Age/MaskyrCity::LineTicks;
    // A line is started at its beginning only, never picked up halfway.
    if((Since==SaidSince&&Window==SaidWindow)||Age%MaskyrCity::LineTicks>=30||
        FVector::Dist2D(Listener,At)>MaskyrCity::Earshot*100.f)return;
    SaidSince=Since;SaidWindow=Window;
    if(SaidVoice.IsValid())SaidVoice->Stop();
    if(auto* S=Sound(FString::Printf(TEXT("voice_%s_%s_%d"),bItalian?TEXT("it"):TEXT("en"),*Kind,Line)))
        SaidVoice=UGameplayStatics::SpawnSoundAtLocation(this,S,At+FVector(0,0,170),FRotator::ZeroRotator,1.f,1,0,Stage);
}
void AMaskyrAudioScene::PlayChat(const FString& Asset,const FVector& At)
{
    if(Asset==ChatSaid)return;
    ChatSaid=Asset;
    // A pause lets a long line finish; the next one cuts it.
    if(Asset.IsEmpty())return;
    if(ChatVoice.IsValid())ChatVoice->Stop();
    ChatVoice=nullptr;
    // Without a file the line is only read.
    if(auto* S=Sound(Asset))ChatVoice=UGameplayStatics::SpawnSoundAtLocation(this,S,At,FRotator::ZeroRotator,1.f,1,0,Stage);
}
void AMaskyrAudioScene::Stop()
{
    ChatSaid.Empty();
    for(auto* Each:{&SquareMusic,&EventMusic,&SaidVoice,&ChatVoice})
    {if(Each->IsValid())(*Each)->Stop();*Each=nullptr;}
    EventKind.Empty();SaidSince=SaidWindow=-1;
    for(auto& A:Voices)if(A.IsValid())A->Stop();
    for(auto& A:Beds)if(A.IsValid())A->Stop();
    for(auto& A:TalkVoices)if(A.IsValid())A->Stop();
    for(auto& A:CueVoices)if(A.IsValid())A->Stop();
    for(auto& A:SwingVoices)if(A.IsValid())A->Stop();
    Voices.Empty();Beds.Empty();TalkVoices.Empty();CueVoices.Empty();SwingVoices.Empty();
}
void AMaskyrAudioScene::EndPlay(const EEndPlayReason::Type Reason)
{Stop();Super::EndPlay(Reason);}
