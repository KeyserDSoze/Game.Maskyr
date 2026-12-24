#include "MaskyrPresentation.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPresentationTest,"Maskyr.Native.VerticalPresentation",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrPresentationTest::RunTest(const FString& Parameters)
{
    using H=EMaskyrContextHint;
    FMaskyrVerticalObservation F;F.State=TEXT("running");F.bAlive=true;F.Tick=10;
    TestTrue(TEXT("No target hint by default"),FMaskyrPresentation::Hint(F,false,false,false)==H::Explore);
    TestTrue(TEXT("Social is contextual"),FMaskyrPresentation::Hint(F,true,false,false)==H::Social);
    F.bSocial=true;
    TestTrue(TEXT("Leave group"),FMaskyrPresentation::Hint(F,true,true,true)==H::Leave);
    F.IncomingUntil=20;F.StunnedUntil=15;
    TestTrue(TEXT("Stun overrides other actions"),FMaskyrPresentation::Hint(F,true,true,true)==H::Stunned);
    F.StunnedUntil=0;
    TestTrue(TEXT("Parry overrides social"),FMaskyrPresentation::Hint(F,true,true,true)==H::Parry);
    F.bAlive=false;
    TestTrue(TEXT("Respawn overrides other actions"),FMaskyrPresentation::Hint(F,true,true,true)==H::Respawn);
    F.State=TEXT("finished");
    TestTrue(TEXT("Terminal has no live action"),FMaskyrPresentation::Hint(F,true,true,true)==H::None);
    TestEqual(TEXT("Remaining time rounds up"),FMaskyrPresentation::Clock(59999),FString(TEXT("01:00")));
    TestEqual(TEXT("Negative time clamped"),FMaskyrPresentation::Clock(-1),FString(TEXT("00:00")));
    TestEqual(TEXT("No strike camera before windup"),FMaskyrPresentation::StrikeCameraPulse(-1),0.f);
    TestTrue(TEXT("Strike camera reaches a bounded peak"),FMaskyrPresentation::StrikeCameraPulse(.66f)>.99f);
    TestTrue(TEXT("Strike camera stays at zero after recovery"),FMath::Abs(FMaskyrPresentation::StrikeCameraPulse(1))<.0001f);
    TestEqual(TEXT("No unconfirmed follow-through"),FMaskyrPresentation::EliminationPhase(20,0,0),-1.f);
    TestTrue(TEXT("Confirmed follow-through advances"),FMaskyrPresentation::EliminationPhase(25,80,0)>FMaskyrPresentation::EliminationPhase(20,80,0));
    TestEqual(TEXT("Follow-through expires"),FMaskyrPresentation::EliminationPhase(40,80,0),-1.f);
    const auto Compact=FMaskyrPresentation::Layout(640,360);
    const auto Large=FMaskyrPresentation::Layout(1920,1080);
    TestTrue(TEXT("Responsive panels"),Compact.Scale<Large.Scale&&Compact.PanelWidth<=640-2*Compact.Margin&&Large.PanelWidth<=1920-2*Large.Margin);
    const auto Menu=FMaskyrPresentation::GameMenu(1280,720);
    auto MainAction=[&Menu](const FMaskyrMenuRect& R){return Menu.MainActionAt(R.X+R.Width*.5f,R.Y+R.Height*.5f);};
    auto OptionsAction=[&Menu](const FMaskyrMenuRect& R){return Menu.OptionsActionAt(R.X+R.Width*.5f,R.Y+R.Height*.5f);};
    TestEqual(TEXT("Previous character click"),MainAction(Menu.PreviousCharacter),EMaskyrGameMenuAction::PreviousCharacter);
    TestEqual(TEXT("Next character click"),MainAction(Menu.NextCharacter),EMaskyrGameMenuAction::NextCharacter);
    TestEqual(TEXT("Palette click"),MainAction(Menu.Palette),EMaskyrGameMenuAction::Palette);
    TestEqual(TEXT("Difficulty click"),MainAction(Menu.Difficulty),EMaskyrGameMenuAction::Difficulty);
    TestEqual(TEXT("Mode click"),MainAction(Menu.Mode),EMaskyrGameMenuAction::Mode);
    TestEqual(TEXT("Start click"),MainAction(Menu.Start),EMaskyrGameMenuAction::StartTraining);
    TestEqual(TEXT("Options click"),MainAction(Menu.Options),EMaskyrGameMenuAction::Options);
    TestEqual(TEXT("Exit click"),MainAction(Menu.Exit),EMaskyrGameMenuAction::Exit);
    TestEqual(TEXT("Quality click"),OptionsAction(Menu.Quality),EMaskyrGameMenuAction::Quality);
    TestEqual(TEXT("Frame limit click"),OptionsAction(Menu.FrameLimit),EMaskyrGameMenuAction::FrameLimit);
    TestEqual(TEXT("VSync click"),OptionsAction(Menu.VSync),EMaskyrGameMenuAction::VSync);
    TestEqual(TEXT("Sensitivity click"),OptionsAction(Menu.Sensitivity),EMaskyrGameMenuAction::Sensitivity);
    TestEqual(TEXT("Hints click"),OptionsAction(Menu.Hints),EMaskyrGameMenuAction::Hints);
    TestEqual(TEXT("Close options click"),OptionsAction(Menu.CloseOptions),EMaskyrGameMenuAction::CloseOptions);
    TestEqual(TEXT("Language click"),OptionsAction(Menu.Language),EMaskyrGameMenuAction::Language);
    for(const bool bGuest:{false,true})
    {
        const auto Tabs=FMaskyrPresentation::HomeTabs(1280,720,bGuest);
        TestEqual(TEXT("Tab count"),Tabs.Count,bGuest?3:6);
        for(int32 I=0;I<Tabs.Count;++I)
        {
            const auto& R=Tabs.Rect[I];
            TestEqual(TEXT("Tab click"),Tabs.IndexAt(R.X+R.Width*.5f,R.Y+R.Height*.5f),I);
            TestTrue(TEXT("Tabs stay above the panels"),R.Y+R.Height<Menu.PanelY&&R.X+R.Width<=1280);
        }
    }
    TestEqual(TEXT("Menu outside hit"),Menu.MainActionAt(0,0),EMaskyrGameMenuAction::None);
    const auto Home=FMaskyrPresentation::HomeMenu(1280,720);
    TestEqual(TEXT("Home sign in click"),Home.ActionAt(Home.SignIn.X+1,Home.SignIn.Y+1),EMaskyrHomeMenuAction::SignIn);
    TestEqual(TEXT("Home local test click"),Home.ActionAt(Home.LocalTest.X+1,Home.LocalTest.Y+1),EMaskyrHomeMenuAction::LocalTest);
    TestEqual(TEXT("Home outside hit"),Home.ActionAt(0,0),EMaskyrHomeMenuAction::None);
    FMaskyrTargetNotice Notice;Notice.Observe(2,10);
    TestEqual(TEXT("The first target is not news"),Notice.Opacity(10),0.f);
    Notice.Observe(5,20);
    TestTrue(TEXT("A new target is announced"),Notice.Opacity(21)>.9f);
    TestEqual(TEXT("The notice fades away"),Notice.Opacity(24),0.f);
    FMaskyrScorePulse P;P.Observe(0,0);P.Observe(120,1);
    TestEqual(TEXT("Own score event"),P.Delta,120);
    TestTrue(TEXT("Visible pulse"),P.Opacity(1.5)>0);
    TestEqual(TEXT("Expires"),P.Opacity(4),0.f);
    P.Observe(20,5);TestEqual(TEXT("Negative score pulse"),P.Delta,-100);
    P.Reset();TestEqual(TEXT("Reset clears"),P.Delta,0);
    return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrTrainingCaptureTest,"Maskyr.Native.TrainingCaptureGate",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrTrainingCaptureTest::RunTest(const FString& Parameters)
{
    FMaskyrVerticalObservation F;F.State=TEXT("running");F.bAlive=true;F.Tick=130;F.Ack=40;F.OwnId=1;
    for(int32 I=0;I<FMaskyrPresentation::DistrictBodies;++I){FMaskyrVerticalBody B;B.Id=I+1;B.Appearance=I%6;B.bVisible=true;B.Motion=TEXT("grounded");B.Position=FVector(1,0,0);if(I==0){B.Speed=5;B.Facing=FVector2D(1,0);}F.Bodies.Add(B);}
    const FVector Origin=FVector::ZeroVector;
    TestTrue(TEXT("Real frame conditions"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));
    F.Bodies.Last().Appearance=11;TestTrue(TEXT("Townsfolk looks are outside the palette"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));
    F.Bodies.Last().Appearance=13;TestFalse(TEXT("Unknown look"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));F.Bodies.Last().Appearance=0;
    TestFalse(TEXT("No rigid fallback"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,false,Origin));
    TestFalse(TEXT("Wrong selected appearance"),FMaskyrPresentation::TrainingCaptureReady(F,1,6,true,Origin));
    TestFalse(TEXT("Wrong palette"),FMaskyrPresentation::TrainingCaptureReady(F,0,8,true,Origin));
    TestFalse(TEXT("No displacement"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,FVector(1,0,0)));
    F.Ack=0;TestFalse(TEXT("No input acknowledgement"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));F.Ack=40;
    F.State=TEXT("finished");TestFalse(TEXT("No terminal substitution"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));
    F.State=TEXT("running");F.Bodies.Pop();TestFalse(TEXT("Incomplete crowd"),FMaskyrPresentation::TrainingCaptureReady(F,0,6,true,Origin));
    return true;
}
#endif
