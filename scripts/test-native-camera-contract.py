"""Portable wiring checks for the native camera. Behavior tests run in Unreal."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class CameraContractTests(unittest.TestCase):
    def test_vertical_camera_sweeps_the_final_desired_position(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        shake=client.index("RotateVector(CameraShake.Offset(Now))")
        sweep=client.index("SweepSingleByChannel",shake)
        resolve=client.index("CameraMotion.Resolve",sweep)
        self.assertLess(shake,sweep)
        self.assertLess(sweep,resolve)
        self.assertIn("SetActorLocationAndRotation(Safe,CameraRotation)",client[resolve:])

    def test_shoulder_and_follow_are_connected_to_vertical_input(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        self.assertIn("EKeys::MiddleMouseButton",client)
        self.assertIn("Controls.SwapShoulder()",client)
        self.assertIn("Controls.UpdateShoulder(Dt)",client)
        self.assertIn("CameraFollow.Update(Origin,Dt,Snap)",client)
        self.assertIn("Controls.ShoulderPosition(Controls.Camera(Follow))",client)
        self.assertIn("bEnableMouseSmoothing=False",read("src/unreal/Config/DefaultInput.ini"))

if __name__=="__main__":
    unittest.main()
