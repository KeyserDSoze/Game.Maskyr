"""Check the editor-to-animation wiring; pose behavior is tested in Unreal."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class AirMotionContractTests(unittest.TestCase):
    def test_grounded_blend_preserves_idle_and_walk_clocks(self):
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        proxy=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("Clip==EMaskyrSkeletalClip::Idle",stage)
        self.assertIn("SkinnedClips[static_cast<int32>(EMaskyrSkeletalClip::Idle)]",stage)
        self.assertIn("MaskyrPresentationMath::IdleWeight",proxy)
        self.assertIn("Advance(Layer.Idle,DeltaSeconds,false)",proxy)
        self.assertIn("ExtractLocomotion(Layer.Base,Layer.Fast,Layer.Idle,Layer.Speed,",proxy)
        self.assertIn("if(Previous.Idle.Sequence.Get()==Owner->LocoIdle.Get())Fresh.Idle=Previous.Idle",proxy)
        self.assertIn("if(!Blend.Active(I))continue",proxy)
        self.assertIn("Layer.Base.Time+DeltaSeconds*Cycles*Layer.Base.Length",proxy)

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
