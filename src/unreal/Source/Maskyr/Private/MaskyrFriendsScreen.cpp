#include "MaskyrFriendsScreen.h"
#include "MaskyrAccountForm.h"
#include "MaskyrClientOptions.h"
#include "MaskyrLanguage.h"
#include "MaskyrSlateStyle.h"
#include "Framework/Application/SlateApplication.h"
#include "HAL/PlatformApplicationMisc.h"
#include "Styling/CoreStyle.h"
#include "Widgets/Input/SButton.h"
#include "Widgets/Input/SEditableTextBox.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/SBoxPanel.h"
#include "Widgets/Text/STextBlock.h"

namespace
{
    const FLinearColor FriendsGold=MaskyrUi::Gold,FriendsIvory=MaskyrUi::Ivory,FriendsMuted=MaskyrUi::Muted,
        FriendsPlain(.040f,.046f,.060f);
    FSlateFontInfo FriendsFont(const TCHAR* Face,int32 Size){return FCoreStyle::GetDefaultFontStyle(FName(Face),Size);}
    // Read again every frame, so changing language updates the panel at once.
    auto FriendsText(const TCHAR* En,const TCHAR* It)
    {return [En,It]{return FText::FromString(MaskyrLanguage::Pick(En,It));};}
    // Buttons never take the keyboard: the play screen keeps its keys.
    TSharedRef<SWidget> FriendsButton(TFunction<FText()> Caption,TFunction<void()> Click,const FLinearColor& Tone)
    {
        return SNew(SButton)
            .ButtonStyle(MaskyrUi::ButtonStyle())
            .IsFocusable(false)
            .HAlign(HAlign_Center)
            .ContentPadding(FMargin(12.f,8.f))
            .ButtonColorAndOpacity(Tone)
            .OnClicked_Lambda([Click]{Click();return FReply::Handled();})
            [
                SNew(STextBlock)
                .Text_Lambda([Caption]{return Caption();})
                .Font(FriendsFont(TEXT("Bold"),13))
                .ColorAndOpacity(FriendsIvory)
            ];
    }
}

void SMaskyrFriends::Construct(const FArguments& InArgs)
{
    Actions=InArgs._Actions;
    const auto Line=[](TFunction<FText()> Text,int32 Size,const FLinearColor& Tone)->TSharedRef<SWidget>
    {
        return SNew(STextBlock)
            .Text_Lambda([Text]{return Text();})
            .AutoWrapText(true)
            .Font(FriendsFont(TEXT("Regular"),Size)).ColorAndOpacity(Tone);
    };
    const auto WithoutRoom=[this]{return Actions.Held()?EVisibility::Collapsed:EVisibility::Visible;};
    const auto InRoom=[this]{return Actions.Held()?EVisibility::Visible:EVisibility::Collapsed;};
    TSharedRef<SVerticalBox> Members=SNew(SVerticalBox);
    for(int32 I=0;I<4;++I)
        Members->AddSlot().AutoHeight().Padding(0.f,2.f)
        [Line([this,I]{return MemberLine(I);},13,FriendsIvory)];
    // Clicks beside the panel still reach the game.
    SetVisibility(EVisibility::SelfHitTestInvisible);
    ChildSlot
    [
        SNew(SBox).HAlign(HAlign_Right).VAlign(VAlign_Center).Padding(FMargin(22.f,0.f))
        .Visibility(EVisibility::SelfHitTestInvisible)
        [
            SNew(SBox).WidthOverride(340.f)
            [
                SNew(SBorder)
                .BorderImage(MaskyrUi::PlateBrush())
                .Padding(FMargin(20.f,18.f))
                [
                    SNew(SVerticalBox)
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,12.f)
                    [
                        SNew(STextBlock).Text_Lambda(FriendsText(TEXT("PLAY WITH FRIENDS"),TEXT("GIOCA CON AMICI")))
                        .Font(MaskyrUi::Font(MaskyrUi::Face::Title,18,40)).ColorAndOpacity(FriendsGold)
                    ]
                    +SVerticalBox::Slot().AutoHeight()
                    [
                        SNew(SVerticalBox).Visibility_Lambda(WithoutRoom)
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,14.f)
                        [FriendsButton(FriendsText(TEXT("Create a room"),TEXT("Crea una stanza")),[this]{Actions.Open(FString());},FriendsPlain)]
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,0.f,0.f,4.f)
                        [Line(FriendsText(TEXT("Or join with a friend's code:"),TEXT("Oppure entra con il codice di un amico:")),13,FriendsMuted)]
                        +SVerticalBox::Slot().AutoHeight()
                        [
                            SNew(SHorizontalBox)
                            +SHorizontalBox::Slot().FillWidth(1.f).Padding(0.f,0.f,6.f,0.f)
                            [
                                SAssignNew(CodeField,SEditableTextBox)
                                .Style(MaskyrUi::FieldStyle())
                                .Font(FriendsFont(TEXT("Bold"),16))
                                .HintText_Lambda(FriendsText(TEXT("Code"),TEXT("Codice")))
                                .OnTextCommitted_Lambda([this](const FText&,ETextCommit::Type How){if(How==ETextCommit::OnEnter)Join();})
                            ]
                            +SHorizontalBox::Slot().AutoWidth()
                            [FriendsButton(FriendsText(TEXT("Join"),TEXT("Entra")),[this]{Join();},FriendsPlain)]
                        ]
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f)
                        [
                            Line([this]{return FText::FromString(bBadCode?MaskyrLanguage::Pick(
                                TEXT("A code has six letters or digits."),TEXT("Il codice ha sei lettere o cifre.")):FString());},12,FriendsGold)
                        ]
                    ]
                    +SVerticalBox::Slot().AutoHeight()
                    [
                        SNew(SVerticalBox).Visibility_Lambda(InRoom)
                        +SVerticalBox::Slot().AutoHeight()
                        [Line(FriendsText(TEXT("Room code, tell it to your friends:"),TEXT("Codice della stanza, dillo ai tuoi amici:")),13,FriendsMuted)]
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,4.f,0.f,12.f)
                        [
                            SNew(SHorizontalBox)
                            +SHorizontalBox::Slot().FillWidth(1.f).VAlign(VAlign_Center)
                            [
                                Line([this]{const auto* Room=Actions.Room();return FText::FromString(Room?Room->Code:FString(TEXT("......")));},30,FriendsGold)
                            ]
                            +SHorizontalBox::Slot().AutoWidth()
                            [
                                FriendsButton(FriendsText(TEXT("Copy"),TEXT("Copia")),[this]
                                {if(const auto* Room=Actions.Room())FPlatformApplicationMisc::ClipboardCopy(*Room->Code);},FriendsPlain)
                            ]
                        ]
                        +SVerticalBox::Slot().AutoHeight()
                        [Members]
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,10.f,0.f,0.f)
                        [
                            Line([this]
                            {
                                const auto* Room=Actions.Room();
                                if(!Room)return FText::GetEmpty();
                                return FText::FromString(FString::Printf(TEXT("%s | %s | %d %s"),*MaskyrLanguage::ModeName(Room->Mode),
                                    *MaskyrLanguage::DifficultyName(Room->Difficulty),Room->Palette,*MaskyrLanguage::Pick(TEXT("looks"),TEXT("aspetti"))));
                            },13,FriendsGold)
                        ]
                        +SVerticalBox::Slot().AutoHeight().Padding(0.f,6.f,0.f,12.f)
                        [
                            Line([this]
                            {
                                const auto* Room=Actions.Room();
                                if(!Room)return FText::FromString(MaskyrLanguage::Pick(TEXT("Opening..."),TEXT("Apertura...")));
                                if(Room->bPlaying)return FText::FromString(MaskyrLanguage::Pick(TEXT("A match is under way."),TEXT("C'\u00E8 una partita in corso.")));
                                return FText::FromString(Room->bHost?
                                    MaskyrLanguage::Pick(TEXT("Press Start when everyone is in."),TEXT("Premi Inizia quando ci siete tutti.")):
                                    MaskyrLanguage::Pick(TEXT("Waiting for the host to start."),TEXT("Aspetta che chi ha creato la stanza inizi.")));
                            },13,FriendsIvory)
                        ]
                        +SVerticalBox::Slot().AutoHeight()
                        [FriendsButton(FriendsText(TEXT("Leave room"),TEXT("Lascia la stanza")),[this]{Actions.Leave();},FriendsPlain)]
                    ]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,10.f,0.f,0.f)
                    [Line([this]{return FText::FromString(Actions.Notice());},13,FriendsGold)]
                    +SVerticalBox::Slot().AutoHeight().Padding(0.f,8.f,0.f,0.f)
                    [
                        Line([this]{return FText::FromString(Actions.ThisPc()?MaskyrLanguage::Pick(
                            TEXT("Friends on other PCs: start the server with start-maskyr.ps1 -Lan. They write the address it shows on their start screen."),
                            TEXT("Amici su altri PC: avvia il server con start-maskyr.ps1 -Lan. Loro scrivono l'indirizzo mostrato nella schermata iniziale.")):FString());},11,FriendsMuted)
                    ]
                ]
            ]
        ]
    ];
}

void SMaskyrFriends::Join()
{
    const FString Code=CodeField->GetText().ToString().TrimStartAndEnd().ToUpper();
    bBadCode=!MaskyrAccountForm::RoomCode(*Code,Code.Len());
    if(bBadCode)return;
    CodeField->SetText(FText::GetEmpty());
    FSlateApplication::Get().SetAllUserFocusToGameViewport();
    Actions.Open(Code);
}
// Four seats: the friends who are in, and the computer for the rest.
FText SMaskyrFriends::MemberLine(int32 Index) const
{
    const auto* Room=Actions.Room();
    if(!Room)return FText::GetEmpty();
    if(!Room->Members.IsValidIndex(Index))
        return FText::FromString(FString::Printf(TEXT("%d.  %s"),Index+1,*MaskyrLanguage::Pick(TEXT("computer"),TEXT("computer"))));
    const FMaskyrRoomMember& Member=Room->Members[Index];
    FString Wears;
    for(int32 I=0;I<8;++I)
        if(Member.Character==MaskyrLookId(I))Wears=MaskyrLanguage::LookName(I);
    FString Text=FString::Printf(TEXT("%d.  %s - %s"),Index+1,
        *(Member.Name.IsEmpty()?MaskyrLanguage::Pick(TEXT("Guest"),TEXT("Ospite")):Member.Name),*Wears);
    if(Member.bHost)Text+=MaskyrLanguage::Pick(TEXT("  (host)"),TEXT("  (capo stanza)"));
    if(Member.bYou)Text+=MaskyrLanguage::Pick(TEXT("  (you)"),TEXT("  (tu)"));
    return FText::FromString(Text);
}
