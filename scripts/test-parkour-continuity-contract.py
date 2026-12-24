"""Check parkour continuity wiring. Behavior is tested in the domain and Unreal suites."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")

class ParkourContractTests(unittest.TestCase):
    def test_horizontal_lock_uses_uncorrected_pose_and_resets_outside_grounded_motion(self):
        blend=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("FootComponentToWorld.TransformPosition(Animated)",blend)
        self.assertIn("FootLocks[Side].Step(",blend)
        self.assertIn("ToVec(HeightTarget+Horizontal)",blend)
        self.assertIn("if(!Solved&&FMath::Abs(Correction)>=.01)",blend)
        self.assertIn("else ResetFootLocks()",blend)
        self.assertIn("LastFootLockFrame[Side]+1u!=FootLockFrame",blend)
    def test_soles_follow_sampled_normals_only_in_the_pose_proxy(self):
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        blend=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("Sample.WorldNormal[Side]=Hit.ImpactNormal",stage)
        self.assertIn("AtFeet.InverseTransformVectorNoScale",stage)
        self.assertIn("SoleAlignment(ToVec(FootNormal[Side])",blend)
        self.assertIn("FMath::Lerp(FootNormal[Side],GoalNormal,GroundAlpha)",blend)
        self.assertNotIn("LineTraceSingle",blend)
    def test_climb_contacts_use_authored_holds_and_remain_cosmetic(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        blend=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn('TryGetArrayField(TEXT("handholds")',client)
        self.assertIn("Move::ClimbPose(",client)
        self.assertIn("ClimbHolds.GetData(),ClimbHolds.Num()",client)
        self.assertIn("Blend->SetLimbs(Local)",stage)
        self.assertIn("ApplyLimbs(Output)",blend)
        self.assertIn('B.Motion==TEXT("traversing")&&!V->bStairWalk&&!V->bDoorWalk&&!V->bRouteJump&&!Sill',client)
        self.assertIn("SetHandContact(Side,AtFeet.InverseTransformPosition",stage)
        self.assertIn("ApplyHandContact(Output)",blend)
        self.assertIn("BoundedTarget(Metres(A)",blend)
        self.assertIn("MaskyrPresentationMath::ClimbRate(",client)
        self.assertNotIn("LineTraceSingle",blend)
    def test_grounded_foot_correction_is_cosmetic_and_sampled_on_game_thread(self):
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        blend=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("LineTraceSingleByObjectType",stage)
        self.assertIn("ECC_WorldStatic",stage)
        self.assertIn("SetFootGround",stage)
        self.assertIn("ApplyFootGround(Output)",blend)
        self.assertIn("FootPlacement::Solve",blend)
        self.assertNotIn("LineTraceSingle",blend)
    def test_grounded_lean_keeps_skinned_feet_on_the_ground_plane(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        stage=read("src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp")
        blend=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("FTransform BodyTransform(BodyRotation,Lunged)",client)
        self.assertIn("SetTorsoLean(TorsoLean)",stage)
        self.assertIn("ApplyTorsoLean(Output)",blend)
        self.assertIn('TEXT("spine_02")',blend)
        self.assertIn('TEXT("spine_03")',blend)
        self.assertIn("Rest.Inverse()*Delta*Rest",blend)
        state=read("src/unreal/Source/Maskyr/Public/MaskyrPracticeView.h")
        self.assertIn("FQuat TorsoLean",state)
        self.assertIn("FQuat::Slerp(V->TorsoLean,TargetLean",client)
        self.assertIn("V.TorsoLean=FQuat::Identity",client)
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

    def test_assisted_wall_approach_uses_authored_normal(self):
        domain=read("src/unity/Assets/Maskyr/Runtime/Rules/VerticalTraversal.cs")
        pick=domain.split("private TraversalLink? PickClimb(",1)[1].split("public bool TryReleaseGrip(",1)[0]
        self.assertIn("link.Outward.X",pick)
        self.assertIn("inward<required",pick)
        self.assertIn("if(input>.2f)",pick)

    def test_native_cadence_uses_snapshot_samples(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        self.assertIn("HorizontalSampleSpeed(",client)
        self.assertIn("SnapshotSpeedAtAge(V.MotionSampleSpeed,V.MotionAge,V.Duration)",client)
        self.assertNotIn("MovementSpeed(Before,V.Position,Dt)",client)

    def test_grounded_sliding_and_route_matching_are_bounded(self):
        domain=read("src/unity/Assets/Maskyr/Runtime/Rules/VerticalTraversal.cs")
        drive=domain.split("public bool TryDrive(",1)[1].split("public bool TryStart(",1)[0]
        self.assertIn("world.HasSupport(entity,next)",drive)
        self.assertIn("Sweep(Position,next)",drive)
        self.assertIn("(allowMove==null||allowMove(from,to))&&world.TrySweep(entity,from,to)",domain)
        self.assertIn("TryDriveAxis(dt,xFirst,.35f)||TryDriveAxis(dt,!xFirst,.35f)",drive)
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        math=read("src/unreal/Source/Maskyr/Public/MaskyrPresentationMath.h")
        self.assertIn("TraversalSegmentMatches(",client)
        self.assertIn("DirectionAlignment(",math)
        self.assertIn("if(Holding)return WasMatched",math)
        self.assertIn("if(!Snap&&B.bVisible",client)

    def test_body_heading_is_persistent_and_resets_on_snap(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        state=read("src/unreal/Source/Maskyr/Public/MaskyrPracticeView.h")
        self.assertIn("MaskyrPresentationMath::HeadingMotion BodyHeading",state)
        self.assertIn("V.BodyHeading.Reset(Rotation.Rotator().Yaw)",client)
        self.assertIn("V.BodyHeading.Step(Desired.Rotator().Yaw,V.RenderedSpeed,Dt)",client)
        self.assertNotIn("V.Rotation=FQuat::Slerp(V.StartRotation,V.TargetRotation,T)",client)

    def test_wall_turn_has_separate_persistent_state(self):
        client=read("src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp")
        state=read("src/unreal/Source/Maskyr/Public/MaskyrPracticeView.h")
        pose=read("src/unreal/Source/Maskyr/Public/MaskyrSkeletalPose.h")
        self.assertIn("FMaskyrWallFacing WallFacing",state)
        self.assertIn("V->WallFacing.Update(",client)
        self.assertIn("V->WallFacing.Reset()",client)
        self.assertIn("struct FMaskyrWallFacing",pose)
        self.assertNotIn("V->Rotation=BodyRotation",client)

    def test_interrupted_pose_blends_keep_independent_clocks(self):
        header=read("src/unreal/Source/Maskyr/Public/MaskyrBlendAnimInstance.h")
        client=read("src/unreal/Source/Maskyr/Private/MaskyrBlendAnimInstance.cpp")
        self.assertIn("FMaskyrPoseLayer Layers[MaskyrPresentationMath::PoseBlend::Capacity]",header)
        self.assertIn("Blend.Begin(Owner->RequestedBlend)",client)
        self.assertIn("if(Slot>=0)",client)
        self.assertIn("if(Matching>=0)Fresh.Base.Time=MatchingLayer.Base.Time",client)
        self.assertIn("Blend.Step(DeltaSeconds)",client)
        self.assertIn("static_cast<float>(Total/(Total+Weight))",client)

if __name__=="__main__":unittest.main()

