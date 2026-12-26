#include "MaskyrSignInScreen.h"
#include "MaskyrLanguage.h"
#include "MaskyrSlateStyle.h"
#include "Styling/CoreStyle.h"
#include "Widgets/Input/SButton.h"
#include "Widgets/Input/SEditableTextBox.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/Text/STextBlock.h"

namespace
{
    const FLinearColor SignInGold=MaskyrUi::Gold,SignInInk(.008f,.010f,.014f,1),SignInIvory=MaskyrUi::Ivory,
        SignInMuted=MaskyrUi::Muted,SignInPlain(.040f,.046f,.060f);
    FSlateFontInfo SignInFont(const TCHAR* Face,int32 Size){return FCoreStyle::GetDefaultFontStyle(FName(Face),Size);}
    // Read again every frame, so changing language updates the screen at once.
    auto SignInText(const TCHAR* En,const TCHAR* It)
    {return [En,It]{return FText::FromString(MaskyrLanguage::Pick(En,It));};}
    TSharedRef<SWidget> SignInButton(TFunction<FText()> Caption,TFunction<void()> Click)
    {
        return SNew(SButton)
            .ButtonStyle(MaskyrUi::ButtonStyle())
            .HAlign(HAlign_Center)
            .ContentPadding(FMargin(12.f,8.f))
            .ButtonColorAndOpacity(SignInPlain)
            .OnClicked_Lambda([Click]{if(Click)Click();return FReply::Handled();})
            [
                SNew(STextBlock)
                .Text_Lambda([Caption]{return Caption();})
                .Font(SignInFont(TEXT("Regular"),14))
                .ColorAndOpacity(SignInIvory)
            ];
    }
}

void SMaskyrSignIn::Construct(const FArguments& InArgs)
{
    Actions=InArgs._Actions;
    const auto Field=[this](TSharedPtr<SEditableTextBox>& Out,TFunction<FText()> Hint,bool bSecret)->TSharedRef<SWidget>
    {
        return SAssignNew(Out,SEditableTextBox)
            .Style(MaskyrUi::FieldStyle())
            .Font(SignInFont(TEXT("Regular"),16))
            .IsPassword(bSecret)
            .HintText_Lambda([Hint]{return Hint();})
            .OnTextCommitted_Lambda([this](const FText&,ETextCommit::Type How){if(How==ETextCommit::OnEnter)Send();});
    };
    const auto ModeButton=[this](TFunction<FText()> Caption,bool bForCreation)->TSharedRef<SWidget>
    {
        return SNew(SButton)
            .ButtonStyle(MaskyrUi::ButtonStyle())
            .HAlign(HAlign_Center)
            .ContentPadding(FMargin(8.f,8.f))
            .ButtonColorAndOpacity_Lambda([this,bForCreation]{return FSlateColor(bCreating==bForCreation?SignInGold:SignInPlain);})
            .OnClicked_Lambda([this,bForCreation]{bCreating=bForCreation;FormProblem=MaskyrAccountForm::Problem::None;return FReply::Handled();})
            [
                SNew(STextBlock)
                .Text_Lambda([Caption]{return Caption();})
                .Font(SignInFont(TEXT("Bold"),14))
                .ColorAndOpacity_Lambda([this,bForCreation]{return FSlateColor(bCreating==bForCreation?SignInInk:SignInIvory);})
            ];
    };
    ChildSlot
    [
        SNew(SBox).HAlign(HAlign_Left).VAlign(VAlign_Center).Padding(FMargin(60.f,0.f))
        [
            SNew(SBox).WidthOverride(430.f)
            [
                SNew(SBorder)
                .BorderImage(MaskyrUi::PlateBrush())
                .Padding(FMargin(28.f,24.f))
                [
                    SNew(SVerticalBox)
                    +SVerticalBox::Slot().AutoHeight()
                    [
                        SNew(STextBlock).Text(FText::FromString(TEXT("MASKYR"))).Font(MaskyrUi::Font(MaskyrUi::Face::Title,36,180)).ColorAndOpacity(SignInGold)
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,18.f)
                    [
                        SNew(STextBlock)
                        .Text_Lambda(SignInText(TEXT("Florence, Piazza del Pavone"),TEXT("Firenze, Piazza del Pavone")))
                        .Font(SignInFont(TEXT("Regular"),13)).ColorAndOpacity(SignInMuted)
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,14.f)
                    [
                        SNew(SHorizontalBox)
                        +SHorizontalBox::Slot().FillWidth(1.f).Padding(0.f,0.f,4.f,0.f)
                        [ModeButton(SignInText(TEXT("Sign in"),TEXT("Accedi")),false)]
                        +SHorizontalBox::Slot().FillWidth(1.f).Padding(4.f,0.f,0.f,0.f)
                        [ModeButton(SignInText(TEXT("Create account"),TEXT("Crea account")),true)]
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                    [Field(NameField,SignInText(TEXT("User name"),TEXT("Nome utente")),false)]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                    [Field(PasswordField,SignInText(TEXT("Password"),TEXT("Password")),true)]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                    [
                        SNew(SBox)
                        .Visibility_Lambda([this]{return bCreating?EVisibility::Visible:EVisibility::Collapsed;})
                        [Field(RepeatField,SignInText(TEXT("Repeat password"),TEXT("Ripeti la password")),true)]
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,8.f)
                    [
                        SNew(STextBlock)
                        .Text(this,&SMaskyrSignIn::Message)
                        .AutoWrapText(true)
                        .Font(SignInFont(TEXT("Regular"),13)).ColorAndOpacity(SignInGold)
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,18.f)
                    [
                        SNew(SButton)
                        .ButtonStyle(MaskyrUi::ButtonStyle())
                        .HAlign(HAlign_Center)
                        .ContentPadding(FMargin(12.f,11.f))
                        .ButtonColorAndOpacity(SignInGold)
                        .IsEnabled_Lambda([this]{return !(Actions.Busy&&Actions.Busy());})
                        .OnClicked_Lambda([this]{Send();return FReply::Handled();})
                        [
                            SNew(STextBlock)
                            .Text_Lambda([this]{return FText::FromString(bCreating?
                                MaskyrLanguage::Pick(TEXT("CREATE AND ENTER"),TEXT("CREA ED ENTRA")):
                                MaskyrLanguage::Pick(TEXT("ENTER"),TEXT("ENTRA")));})
                            .Font(SignInFont(TEXT("Bold"),16)).ColorAndOpacity(SignInInk)
                        ]
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                    [SignInButton(SignInText(TEXT("Local test without an account"),TEXT("Test locale senza account")),
                        [this]{if(UseServer()&&Actions.PlayAsGuest)Actions.PlayAsGuest();})]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                    [
                        SNew(SHorizontalBox)
                        +SHorizontalBox::Slot().FillWidth(1.f).Padding(0.f,0.f,4.f,0.f)
                        [SignInButton(SignInText(TEXT("Italiano"),TEXT("English")),Actions.ToggleLanguage)]
                        +SHorizontalBox::Slot().FillWidth(1.f).Padding(4.f,0.f,0.f,0.f)
                        [SignInButton(SignInText(TEXT("Quit game"),TEXT("Esci dal gioco")),Actions.Quit)]
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,14.f,0.f,0.f)
                    [
                        SNew(SVerticalBox)
                        .Visibility(Actions.SetServer?EVisibility::Visible:EVisibility::Collapsed)
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,4.f)
                        [
                            SNew(STextBlock)
                            .Text_Lambda(SignInText(TEXT("Server address (this PC: 127.0.0.1; a friend's: ask them)"),
                                TEXT("Indirizzo del server (questo PC: 127.0.0.1; di un amico: chiedilo)")))
                            .AutoWrapText(true)
                            .Font(SignInFont(TEXT("Regular"),11)).ColorAndOpacity(SignInMuted)
                        ]
                        +SVerticalBox::Slot().AutoHeight()
                        [
                            SAssignNew(ServerField,SEditableTextBox)
                            .Style(MaskyrUi::FieldStyle())
                            .Font(SignInFont(TEXT("Regular"),14))
                            .Text(FText::FromString(Actions.Server))
                        ]
                    ]
                ]
            ]
        ]
    ];
}

TSharedPtr<SWidget> SMaskyrSignIn::FirstField() const
{
    return NameField;
}

bool SMaskyrSignIn::UseServer()
{
    if(!Actions.SetServer)return true;
    const FString Address=ServerField->GetText().ToString().TrimStartAndEnd();
    if(!MaskyrAccountForm::ServerAddress(*Address,Address.Len()))
    {FormProblem=MaskyrAccountForm::Problem::Server;return false;}
    FormProblem=MaskyrAccountForm::Problem::None;
    Actions.SetServer(Address);
    return true;
}

void SMaskyrSignIn::Send()
{
    if((Actions.Busy&&Actions.Busy())||!UseServer())return;
    const FString User=NameField->GetText().ToString().TrimStartAndEnd();
    const FString Secret=PasswordField->GetText().ToString(),Repeated=RepeatField->GetText().ToString();
    const auto Problem=MaskyrAccountForm::Check(bCreating,*User,User.Len(),*Secret,Secret.Len(),*Repeated,Repeated.Len());
    FormProblem=Problem;
    if(Problem!=MaskyrAccountForm::Problem::None)return;
    PasswordField->SetText(FText::GetEmpty());
    RepeatField->SetText(FText::GetEmpty());
    if(Actions.Submit)Actions.Submit(bCreating,User,Secret);
}

FText SMaskyrSignIn::Message() const
{
    switch(FormProblem)
    {
        case MaskyrAccountForm::Problem::Name:
            return FText::FromString(bCreating?
                MaskyrLanguage::Pick(TEXT("Name: 3 to 20 letters, digits, dot, dash or underscore."),
                    TEXT("Nome: da 3 a 20 lettere, cifre, punto, trattino o trattino basso.")):
                MaskyrLanguage::Pick(TEXT("Write your user name."),TEXT("Scrivi il nome utente.")));
        case MaskyrAccountForm::Problem::Password:
            return FText::FromString(bCreating?
                MaskyrLanguage::Pick(TEXT("Password: 8 to 64 characters."),TEXT("Password: da 8 a 64 caratteri.")):
                MaskyrLanguage::Pick(TEXT("Write your password."),TEXT("Scrivi la password.")));
        case MaskyrAccountForm::Problem::Mismatch:
            return FText::FromString(MaskyrLanguage::Pick(TEXT("The two passwords differ."),TEXT("Le due password sono diverse.")));
        case MaskyrAccountForm::Problem::Server:
            return FText::FromString(MaskyrLanguage::Pick(TEXT("Write the server address as four numbers, for example 192.168.1.20."),
                TEXT("Scrivi l'indirizzo del server come quattro numeri, per esempio 192.168.1.20.")));
        case MaskyrAccountForm::Problem::None:break;
    }
    return FText::FromString(Actions.Status?Actions.Status():FString());
}
