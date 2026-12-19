"""Geometry and integration checks for the district boundary and interior trim."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
BOUNDARY=runpy.run_path(str(ROOT/"scripts/district-boundaries.py"))

class BoundaryTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=BOUNDARY["plan"](LAYOUT)

    def test_deterministic_noncolliding_and_bounded(self):
        self.assertEqual(self.parts,BOUNDARY["plan"](LAYOUT))
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertLess(len(self.parts),3000)
        for p in self.parts:
            self.assertFalse(p["collision"])
            self.assertTrue(all(v>0 for v in p["size"]))
            self.assertTrue(all(abs(v)<95 for v in p["center"][:2]))
            self.assertLessEqual(p["center"][2]+p["size"][2]/2,35)

    def test_all_edges_and_distant_skyline(self):
        for side in ("W","E","S","N"):
            edge=[p for p in self.parts if p.get("side")==side]
            self.assertTrue(any(p["feature"]=="boundary-coping" for p in edge))
            distant=[p for p in edge if p["feature"]=="distant-building"]
            self.assertGreaterEqual(len(distant),4)
            axis=0 if side in ("W","E") else 1
            limit=60 if axis==0 else 50
            for p in distant:
                self.assertGreater(abs(p["center"][axis])-p["size"][axis]/2,limit+.2)

    def test_interior_trim_avoids_passage_openings(self):
        for p in self.parts:
            if p["feature"]!="interior-trim":continue
            for a,b,c,d in p.get("openings",[]):
                u0,u1,z0,z1=p["rect"]
                self.assertFalse(min(u1,b)-max(u0,a)>1e-5 and min(z1,d)-max(z0,c)>1e-5)

    def test_missing_collision_wall_is_rejected(self):
        changed={**LAYOUT,"boxes":LAYOUT["boxes"][2:]}
        with self.assertRaises(ValueError):BOUNDARY["plan"](changed)

    def test_skyline_buildings_do_not_overlap_each_other(self):
        buildings=[p for p in self.parts if p["feature"]=="distant-building"]
        for i,a in enumerate(buildings):
            for b in buildings[i+1:]:
                overlap=all(abs(a["center"][k]-b["center"][k])<
                    (a["size"][k]+b["size"][k])/2-.001 for k in (0,1))
                self.assertFalse(overlap,(a["name"],b["name"]))

    def test_doorways_use_grounded_presentation(self):
        client=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text()
        self.assertIn("TraversalSegmentMatches(",client)
        self.assertIn("V.bDoorWalk=true",client)
        self.assertIn('V->bStairWalk||V->bDoorWalk',client)
        self.assertIn('B.Motion==TEXT("grounded")||V->bDoorWalk||V->bStairWalk',client)

    def test_rooftop_jump_presentation_uses_authored_paths(self):
        client=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text()
        self.assertIn('Kind==TEXT("jump")',client)
        self.assertIn('L.JumpPath',client)
        self.assertIn('V->bRouteJump?FString(TEXT("airborne"))',client)
        jumps=[l for l in LAYOUT["links"] if l["kind"]=="jump"]
        self.assertTrue(jumps)
        for link in jumps:
            self.assertGreaterEqual(len(link["path"]),2)
            self.assertEqual(link["path"][0],link["entry"])
            self.assertEqual(link["path"][-1],link["exit"])

    def test_editor_and_checkpoint_evidence_are_connected(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        dev=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn("district-boundaries.py",editor)
        self.assertIn('"boundarySourceSha256"',editor)
        self.assertIn("boundarySourceSha256",dev)

    def test_space_uses_authoritative_jump_intent(self):
        client=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text()
        space=client.split("WasInputKeyJustPressed(EKeys::SpaceBar)",1)[1].split("else if(NearbyDropLink",1)[0]
        self.assertIn('VerticalAction=TEXT("jump")',space)
        self.assertNotIn('VerticalAction=TEXT("traverse")',space)

if __name__=="__main__":unittest.main()
