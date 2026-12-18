#include "MaskyrPresentationBenchmark.h"
#include "MaskyrStudyStage.h"
#include "HAL/PlatformTime.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"

bool FMaskyrPresentationBenchmark::Run(AMaskyrStudyStage& Stage,FString& Report)
{
    check(IsInGameThread());
    constexpr int32 Warmup=30,Frames=180;
    TArray<TSharedPtr<FJsonValue>> Rows;
    const int32 StaticCount=Stage.InstanceCount();
    for(int32 Crowd:{100,200,300})
    {
        TArray<FMaskyrGait> Gaits;Gaits.SetNum(Crowd);
        TArray<double> Times;Times.Reserve(Frames);
        for(int32 Frame=0;Frame<Warmup+Frames;++Frame)
        {
            const double Begin=FPlatformTime::Seconds();
            Stage.BeginBodies();
            for(int32 I=0;I<Crowd;++I)
            {
                const double T=Frame/60.0,Angle=(I%20)*2*PI/20.0;
                const double Radius=200+(I/20)*45;
                const FVector P(FMath::Cos(Angle+T*.18)*Radius,FMath::Sin(Angle+T*.18)*Radius,100);
                const bool Detail=FMaskyrArtStudy::Detailed(FVector::Dist(P,FVector(0,0,100)),false);
                Gaits[I].Advance(1.3f,1.0/60);
                Stage.AddBody(I%4,Gaits[I].Sample(I+1,Gaits[I].Speed,T),Detail,
                    FTransform(FRotator(0,FMath::RadiansToDegrees(Angle+T*.18)+90,0),P));
            }
            if(!Stage.EndBodies())return false;
            if(Frame>=Warmup)Times.Add((FPlatformTime::Seconds()-Begin)*1000.0);
        }
        const int32 Instances=Stage.InstanceCount()-StaticCount;
        const int32 Batches=Stage.ActiveBatches();
        if(Instances<Crowd*5||Instances>Crowd*24||Batches<=0||Batches>90)return false;
        int32 Over=0;
        for(double Ms:Times){if(!FMath::IsFinite(Ms)||Ms<0)return false;if(Ms>1000.0/60)++Over;}
        Times.Sort();
        auto Row=MakeShared<FJsonObject>();
        Row->SetNumberField(TEXT("crowd"),Crowd);Row->SetNumberField(TEXT("frames"),Frames);
        Row->SetNumberField(TEXT("instances"),Instances);Row->SetNumberField(TEXT("batches"),Batches);
        Row->SetNumberField(TEXT("p50Ms"),Times[89]);Row->SetNumberField(TEXT("p95Ms"),Times[170]);
        Row->SetNumberField(TEXT("maxMs"),Times.Last());Row->SetNumberField(TEXT("overBudget"),Over);
        Rows.Add(MakeShared<FJsonValueObject>(Row));
        Stage.BeginBodies();if(!Stage.EndBodies())return false;
    }
    auto Root=MakeShared<FJsonObject>();Root->SetStringField(TEXT("metric"),TEXT("cpu-submission"));
    Root->SetArrayField(TEXT("samples"),Rows);
    return FJsonSerializer::Serialize(Root,TJsonWriterFactory<>::Create(&Report));
}
