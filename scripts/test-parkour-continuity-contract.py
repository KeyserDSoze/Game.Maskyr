"""Check parkour continuity wiring. Behavior is tested in the domain and Unreal suites."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class ParkourContractTests(unittest.TestCase):
    def test_jump_carries_velocity_and_load_scale(self):
        domain=read("src/unity/Assets/Maskyr/Runtime/Rules/VerticalTraversal.cs")
        takeoff=domain.split("public bool TryJump(",1)[1].split("public TraversalState StepAirborne(",1)[0]
        self.assertIn("jumpVelocityX=velocityX",takeoff)
        self.assertIn("speedScale",takeoff)
        self.assertIn("SteerAir(x,z,running)",takeoff)
        self.assertIn("velocityX=jumpVelocityX;velocityZ=jumpVelocityZ",domain)
        self.assertIn("(running?RunSpeed:WalkSpeed)*speedScale",domain)

    def test_climb_profile_uses_forward_entry_velocity(self):
        domain=read("src/unity/Assets/Maskyr/Runtime/Rules/VerticalTraversal.cs")
        self.assertIn("climbEntryRatio=forward<=0",domain)
        self.assertIn("ClimbProgress(start,climbEntryRatio)",domain)
        self.assertIn("ClimbProgress(end,climbEntryRatio)",domain)

    def test_wall_turn_has_separate_persistent_state(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        state=read("src/unreal/Source/Maskyr/Public/MaskyrPracticeView.h")
        pose=read("src/unreal/Source/Maskyr/Public/MaskyrSkeletalPose.h")
        self.assertIn("FMaskyrWallFacing WallFacing",state)
        self.assertIn("V->WallFacing.Update(",client)
        self.assertIn("V->WallFacing.Reset()",client)
        self.assertIn("struct FMaskyrWallFacing",pose)
        self.assertNotIn("V->Rotation=BodyRotation",client)

if __name__=="__main__":unittest.main()
