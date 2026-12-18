"""Check the wall-facing pose reaches the current rendered transform."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
class ClimbContractTests(unittest.TestCase):
    def test_wall_rotation_precedes_body_transform(self):
        client=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text()
        wall=client.index("FMaskyrSkeletalPose::FaceWall(")
        transform=client.index("const FTransform BodyTransform(")
        render=client.index("Stage->AddSkinnedBody(",transform)
        self.assertLess(wall,transform)
        self.assertLess(transform,render)

if __name__=="__main__":
    unittest.main()
