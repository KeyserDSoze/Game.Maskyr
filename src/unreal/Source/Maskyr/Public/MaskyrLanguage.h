#pragma once
#include "CoreMinimal.h"
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"

// Every text the player reads is picked here. The choice made in the settings wins over the system.
namespace MaskyrLanguage
{
    // -1 follows the system, 0 English, 1 Italian.
    inline int32 Choice=-1;
    inline bool Italian()
    {
        return Choice>=0?Choice==1:FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it");
    }
    inline FString Pick(const TCHAR* En,const TCHAR* It){return Italian()?It:En;}
    inline FString ModeName(const FString& Mode)
    {
        if(Mode==TEXT("contract"))return Pick(TEXT("Contract"),TEXT("Contratto"));
        if(Mode==TEXT("wanted"))return Pick(TEXT("Wanted"),TEXT("Ricercato"));
        if(Mode==TEXT("assassinate"))return Pick(TEXT("Assassinate"),TEXT("Assassinio"));
        if(Mode==TEXT("manhunt"))return Pick(TEXT("Manhunt"),TEXT("Caccia"));
        return TEXT("Deathmatch");
    }
    inline FString DifficultyName(const FString& Difficulty)
    {
        if(Difficulty==TEXT("beginner"))return Pick(TEXT("Beginner"),TEXT("Principiante"));
        return Difficulty==TEXT("expert")?Pick(TEXT("Expert"),TEXT("Esperto")):Pick(TEXT("Standard"),TEXT("Normale"));
    }
    // One of the eight looks a player can wear, by appearance number.
    inline FString LookName(int32 Id)
    {
        const TCHAR* En[]={TEXT("Noble"),TEXT("Alchemist"),TEXT("Mercenary"),TEXT("Phantom"),TEXT("Merchant"),TEXT("Scholar"),TEXT("Artisan"),TEXT("Pilgrim")};
        const TCHAR* It[]={TEXT("Nobile"),TEXT("Alchimista"),TEXT("Mercenario"),TEXT("Fantasma"),TEXT("Mercante"),TEXT("Studioso"),TEXT("Artigiano"),TEXT("Pellegrino")};
        return Id>=0&&Id<8?Pick(En[Id],It[Id]):FString();
    }
}
