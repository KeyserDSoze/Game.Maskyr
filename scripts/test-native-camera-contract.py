"""Portable wiring checks for the native camera. Behavior tests run in Unreal."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class CameraContractTests(unittest.TestCase):
    def test_free_look_return_uses_elapsed_time_and_handles_focus_loss(self):
        controls=read("src/unreal/Source/Maskyr/Private/MaskyrViewControls.cpp")
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        self.assertIn("MaskyrPresentationMath::DampingAlpha(18.,Dt)",controls)
        self.assertIn("if(!Focused)Controls.UpdateFreeLook(false,Dt)",client)
        self.assertIn("if(!FMath::IsFinite(Dt)||Dt<=0.)return;",controls)

    def test_vertical_camera_sweeps_the_final_desired_position(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        shake=client.index("RotateVector(Shake)")
        sweep=client.index("SweepSingleByChannel",shake)
        final=client.index("ClearFor(Desired)",sweep)
        resolve=client.index("CameraMotion.Resolve",final)
        self.assertLess(shake,sweep)
        self.assertLess(sweep,final)
        self.assertLess(final,resolve)
        self.assertIn("SetActorLocationAndRotation(Safe,CameraRotation)",client[resolve:])

    def test_shoulder_and_follow_are_connected_to_vertical_input(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        self.assertIn("EKeys::MiddleMouseButton",client)
        self.assertIn("Controls.SwapShoulder()",client)
        self.assertIn("Controls.UpdateShoulder(Dt)",client)
        self.assertIn("CameraFollow.Update(Origin,Dt,Snap)",client)
        self.assertIn("Controls.ShoulderPosition(Controls.Camera(Follow),Scale)",client)
        self.assertIn("CameraShoulder.NeedsAlternate(PreferredClear)",client)
        self.assertIn("CameraShoulder.Update(PreferredClear,OtherClear,Dt)",client)
        self.assertIn("CameraShoulder.Reset()",client)
        self.assertIn("bEnableMouseSmoothing=False",read("src/unreal/Config/DefaultInput.ini"))

if __name__=="__main__":
    unittest.main()
