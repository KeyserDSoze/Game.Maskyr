"""Check the editor-to-animation wiring; pose behavior is tested in Unreal."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class AirMotionContractTests(unittest.TestCase):
    def test_landing_overlays_locomotion_without_switching_to_land_clip(self):
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        proxy=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("AirMotion.FindOrAdd(Id).Update(",stage)
        self.assertIn("Blend->SetLanding(",stage)
        self.assertIn("Blend->SetLocomotion(",stage)
        self.assertIn("AirMotion.Remove(Pair.Key)",stage)
        self.assertIn("1.f-LandingWeight",proxy)
        self.assertIn("else {Landing=FMaskyrClipState();LandingWeight=0.f;}",proxy)

if __name__=="__main__":
    unittest.main()
