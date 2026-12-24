#pragma once
#include "CoreMinimal.h"
#include "Widgets/SCompoundWidget.h"
#include "MaskyrRoomState.h"

class SEditableTextBox;

// What the friends panel asks of the game.
struct FMaskyrFriendsActions
{
    // An empty code creates a room.
    TFunction<void(const FString&)> Open;
    TFunction<void()> Leave;
    TFunction<const FMaskyrRoomState*()> Room;
    // Whether a room is held or being opened, the last refusal, and whether the server is this PC.
    TFunction<bool()> Held,ThisPc;
    TFunction<FString()> Notice;
};

// Create a room or join a friend's one with its code, beside the play panel.
class SMaskyrFriends:public SCompoundWidget
{
public:
    SLATE_BEGIN_ARGS(SMaskyrFriends){}
        SLATE_ARGUMENT(FMaskyrFriendsActions,Actions)
    SLATE_END_ARGS()
    void Construct(const FArguments& InArgs);
private:
    FMaskyrFriendsActions Actions;
    TSharedPtr<SEditableTextBox> CodeField;
    bool bBadCode=false;
    void Join();
    FText MemberLine(int32 Index) const;
};
