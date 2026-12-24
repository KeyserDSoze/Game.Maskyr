#pragma once
#include "CoreMinimal.h"
#include "Widgets/SCompoundWidget.h"
#include "MaskyrAccountForm.h"

class SEditableTextBox;

// What the start screen asks of the game.
struct FMaskyrSignInActions
{
    TFunction<void(bool,const FString&,const FString&)> Submit;
    TFunction<void()> PlayAsGuest,ToggleLanguage,Quit;
    // The server address, asked only when the game talks to the server itself.
    FString Server;
    TFunction<void(const FString&)> SetServer;
    // The message about the last request, and whether one is still running.
    TFunction<FString()> Status;
    TFunction<bool()> Busy;
};

// Sign in or create a local account. It holds nothing once a form has been sent.
class SMaskyrSignIn:public SCompoundWidget
{
public:
    SLATE_BEGIN_ARGS(SMaskyrSignIn){}
        SLATE_ARGUMENT(FMaskyrSignInActions,Actions)
    SLATE_END_ARGS()
    void Construct(const FArguments& InArgs);
    TSharedPtr<SWidget> FirstField() const;
private:
    FMaskyrSignInActions Actions;
    TSharedPtr<SEditableTextBox> NameField,PasswordField,RepeatField,ServerField;
    bool bCreating=false;
    MaskyrAccountForm::Problem FormProblem=MaskyrAccountForm::Problem::None;
    bool UseServer();
    void Send();
    FText Message() const;
};
