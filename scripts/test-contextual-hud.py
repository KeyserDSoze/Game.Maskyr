"""Regression checks for contextual hints and the dedicated release command."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text()

class ContextualHudTests(unittest.TestCase):
    def test_empty_hint_does_not_draw_a_card(self):
        hud=read('src/unreal/Source/Maskyr/Private/MaskyrPracticeHUD.cpp')
        self.assertIn('if(!Hint.IsEmpty())\n        {\n            const float Y=',hud)
        # What the keys do hangs on the thing itself; no card of keys at the foot.
        self.assertIn('DrawPrompts(*View,W,H);',hud)
        self.assertNotIn('X   Open the door',hud)
        self.assertNotIn('S / C   DROP',hud)
        self.assertIn('if(View->ClientOptions().bHints&&PlayerOwner->IsInputKeyDown(EKeys::F1))',hud)

    def test_release_has_a_dedicated_wire_action(self):
        client=read('src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp')
        domain=read('src/unity/Assets/Maskyr/Runtime/Rules/VerticalPracticeArena.cs')
        self.assertIn('WasInputKeyJustPressed(EKeys::C)',client)
        self.assertIn('Action==VerticalAction.Release',domain)
        self.assertIn('TryReleaseGrip()',domain)
        self.assertNotIn('TryReleaseGrip(inputs',domain)
        self.assertNotIn('WasInputKeyJustPressed(EKeys::S)',client)

    def test_runtime_uses_the_rendered_district(self):
        self.assertIn('VerticalDistrict.CreatePiazza',read('src/tools/MatchHarness/LiveDistrict.cs'))
        self.assertIn('LiveDistrict.Current',read('src/tools/MatchHarness/VerticalSimulation.cs'))
        self.assertIn('VerticalDistrict.CreatePiazza()',read('src/tools/UnrealWorker/VerticalWorker.cs'))
        for path in ('src/tools/MatchHarness/VerticalSimulation.cs','src/tools/UnrealWorker/VerticalWorker.cs'):
            source=read(path)
            self.assertIn('.Seats(seed)',source)
            self.assertIn('.Roster.Civilians',source)
        self.assertIn('map=VerticalDistrict.IdPiazza',read('src/tools/MatchHarness/VerticalRoom.cs'))

if __name__=='__main__':unittest.main()

