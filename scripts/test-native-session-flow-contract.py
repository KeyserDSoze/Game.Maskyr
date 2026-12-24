"""Portable wiring checks for leaving, re-entering and restarting a test. Behavior tests run in Unreal."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
PRIVATE=ROOT/"src/unreal/Source/Maskyr/Private"
def read(name):return (PRIVATE/name).read_text(encoding="utf-8")
def body(source,signature):
    start=source.index(signature)
    open_brace=source.index("{",start)
    depth=0
    for index in range(open_brace,len(source)):
        depth+={"{":1,"}":-1}.get(source[index],0)
        if not depth:return source[open_brace:index+1]
    raise ValueError(signature)

class SessionFlowContractTests(unittest.TestCase):
    def test_every_way_out_of_a_match_drops_its_bodies(self):
        view=read("MaskyrPracticeView.cpp")
        menu=read("MaskyrGameMenu.cpp")
        reset=body(view,"void AMaskyrPracticeView::ResetMatchState()")
        self.assertIn("Stage->ResetMatchBodies()",reset)
        self.assertIn("PreviewChoice=-1",reset)
        self.assertIn("bTerminal=bFailed=",reset)
        self.assertIn("ResetMatchState();",body(view,"void AMaskyrPracticeView::ReturnToMenu()"))
        self.assertIn("ResetMatchState();",body(menu,"void AMaskyrPracticeView::EnterGameMenu()"))
        # A test against the computer and a match with friends start through the same door.
        self.assertIn("EnterMatch(",body(menu,"void AMaskyrPracticeView::OnTrainingResponse("))
        self.assertIn("EnterMatch(",body(read("MaskyrFriends.cpp"),"bool AMaskyrPracticeView::UpdateFriends("))
        self.assertIn("ResetMatchState();",body(menu,"void AMaskyrPracticeView::EnterMatch("))

    def test_home_preview_never_locks_the_menu(self):
        tick=body(read("MaskyrPracticeView.cpp"),"void AMaskyrPracticeView::MenuTick(double Now)")
        preview=tick[:tick.index("GetFirstPlayerController")]
        # One skeletal mesh is kept per id, so a different look needs a fresh body.
        self.assertIn("if(PreviewChoice!=Menu.Appearance())",preview)
        self.assertNotIn("Fail()",preview)

    def test_home_menu_keeps_its_own_escape(self):
        tick=body(read("MaskyrPracticeView.cpp"),"void AMaskyrPracticeView::Tick(float DeltaSeconds)")
        escape=tick.index("EKeys::Escape")
        self.assertIn("!bInMenu&&",tick[tick.rindex("\n",0,escape):escape])

    def test_a_test_can_be_restarted_from_scratch(self):
        view=read("MaskyrPracticeView.cpp")
        tick=body(view,"void AMaskyrPracticeView::Tick(float DeltaSeconds)")
        self.assertIn("EKeys::BackSpace",tick)
        self.assertIn("RestartTraining();",tick)
        restart=body(view,"void AMaskyrPracticeView::RestartTraining()")
        self.assertIn("CanRestartTraining()",restart)
        self.assertLess(restart.index("ReturnToMenu()"),restart.index("RequestTraining()"))
        self.assertIn("EnterGameMenu()",restart)
        hud=read("MaskyrPracticeHUD.cpp")
        self.assertIn("BACKSPACE  Restart",hud)
        self.assertIn("BACKSPACE  Ricomincia",hud)

if __name__=="__main__":
    unittest.main()
