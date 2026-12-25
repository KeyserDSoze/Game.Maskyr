#include "MaskyrClientOptions.h"
#include "MaskyrPracticeView.h"
#include "MaskyrLanguage.h"
#include "Engine/Engine.h"
#include "GameFramework/GameUserSettings.h"
#include "Misc/ConfigCacheIni.h"

namespace {const TCHAR* Section=TEXT("Maskyr.Client");}
void AMaskyrPracticeView::LoadClientOptions()
{
    if(GConfig)
    {
        GConfig->GetInt(Section,TEXT("Quality"),Options.Quality,GGameUserSettingsIni);
        GConfig->GetInt(Section,TEXT("FrameLimit"),Options.FrameLimit,GGameUserSettingsIni);
        GConfig->GetInt(Section,TEXT("Sensitivity"),Options.Sensitivity,GGameUserSettingsIni);
        GConfig->GetBool(Section,TEXT("VSync"),Options.bVSync,GGameUserSettingsIni);
        GConfig->GetBool(Section,TEXT("Hints"),Options.bHints,GGameUserSettingsIni);
        FString Language;
        if(GConfig->GetString(Section,TEXT("Language"),Language,GGameUserSettingsIni))
            MaskyrLanguage::Choice=Language==TEXT("it")?1:Language==TEXT("en")?0:-1;
    }
    ApplyClientOptions(false);
}
void AMaskyrPracticeView::ApplyClientOptions(bool bSave)
{
    Options.Normalize();
    if(GEngine)
        if(auto* Settings=GEngine->GetGameUserSettings())
        {
            Settings->SetOverallScalabilityLevel(Options.Quality);
            Settings->SetResolutionScaleValueEx(Options.ResolutionScale());
            Settings->SetFrameRateLimit(static_cast<float>(Options.FrameLimit));
            Settings->SetVSyncEnabled(Options.bVSync);
            Settings->ApplyNonResolutionSettings();
            if(bSave)Settings->SaveSettings();
        }
    if(bSave&&GConfig)
    {
        GConfig->SetInt(Section,TEXT("Quality"),Options.Quality,GGameUserSettingsIni);
        GConfig->SetInt(Section,TEXT("FrameLimit"),Options.FrameLimit,GGameUserSettingsIni);
        GConfig->SetInt(Section,TEXT("Sensitivity"),Options.Sensitivity,GGameUserSettingsIni);
        GConfig->SetBool(Section,TEXT("VSync"),Options.bVSync,GGameUserSettingsIni);
        GConfig->SetBool(Section,TEXT("Hints"),Options.bHints,GGameUserSettingsIni);
        GConfig->Flush(false,GGameUserSettingsIni);
    }
}

void AMaskyrPracticeView::LoadTrainingPreferences()
{
    if(!GConfig||!ReviewCaptureFile.IsEmpty())return;
    FMaskyrTrainingPreferences Preferences;
    GConfig->GetInt(TEXT("Maskyr.Training"),TEXT("Choice"),Preferences.Choice,GGameUserSettingsIni);
    GConfig->GetInt(TEXT("Maskyr.Training"),TEXT("Palette"),Preferences.Palette,GGameUserSettingsIni);
    GConfig->GetInt(TEXT("Maskyr.Training"),TEXT("Difficulty"),Preferences.Difficulty,GGameUserSettingsIni);
    GConfig->GetInt(TEXT("Maskyr.Training"),TEXT("Mode"),Preferences.Mode,GGameUserSettingsIni);
    Preferences.Normalize();
    TrainingChoice=Preferences.Choice;TrainingPalette=Preferences.Palette;TrainingDifficulty=Preferences.Difficulty;TrainingMode=Preferences.Mode;
}
void AMaskyrPracticeView::SaveTrainingPreferences()
{
    if(!GConfig||!ReviewCaptureFile.IsEmpty())return;
    FMaskyrTrainingPreferences Preferences{TrainingChoice,TrainingPalette,TrainingDifficulty,TrainingMode};Preferences.Normalize();
    GConfig->SetInt(TEXT("Maskyr.Training"),TEXT("Choice"),Preferences.Choice,GGameUserSettingsIni);
    GConfig->SetInt(TEXT("Maskyr.Training"),TEXT("Palette"),Preferences.Palette,GGameUserSettingsIni);
    GConfig->SetInt(TEXT("Maskyr.Training"),TEXT("Difficulty"),Preferences.Difficulty,GGameUserSettingsIni);
    GConfig->SetInt(TEXT("Maskyr.Training"),TEXT("Mode"),Preferences.Mode,GGameUserSettingsIni);
    GConfig->Flush(false,GGameUserSettingsIni);
}
