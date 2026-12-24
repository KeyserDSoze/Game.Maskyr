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
}
