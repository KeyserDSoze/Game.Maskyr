"""Check the visual arch geometry against the authored covered passages."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
P=runpy.run_path(str(ROOT/"scripts/district-gallery-arches.py"))

class GalleryTests(unittest.TestCase):
    def test_deterministic_arches_on_both_faces(self):
        parts=P["plan"](LAYOUT)
        self.assertEqual(parts,P["plan"](LAYOUT))
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        arches=[p for p in parts if p["feature"]=="gallery-arch"]
        self.assertEqual({p["passage"] for p in arches},{p["id"] for p in LAYOUT["passages"]})
        for p in LAYOUT["passages"]:
            group=[a for a in arches if a["passage"]==p["id"]]
            self.assertEqual(len(group),8)
            self.assertEqual({a["face"] for a in group},{-1,1})
            self.assertTrue(all(a["shape"]=="ArchStone" for a in group))
        self.assertTrue(all(not p["collision"] and min(p["size"])>0 for p in parts))
        self.assertLess(len(parts),500)

    def test_spandrels_leave_the_walkway_and_lower_windows_clear(self):
        passages={p["id"]:p for p in LAYOUT["passages"]}
        for part in P["plan"](LAYOUT):
            p=passages[part["passage"]]
            if part["feature"]=="gallery-spandrel":
                self.assertGreaterEqual(part["center"][2]-part["size"][2]/2,p["height"]+1.77-.001)
                self.assertLessEqual(part["center"][2]+part["size"][2]/2,p["height"]+2.101)
                along=0 if p["alongX"] else 1
                self.assertGreaterEqual(part["center"][along]-part["size"][along]/2,p["min"][along]-.001)
                self.assertLessEqual(part["center"][along]+part["size"][along]/2,p["max"][along]+.001)

    def test_requires_existing_arch_mesh_and_native_evidence(self):
        self.assertIn("ArchStone",runpy.run_path(str(ROOT/"scripts/district-meshes.py"))["build"]())
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        for token in ("galleryArchSourceSha256","galleryArchInstances"):
            self.assertIn(token,editor)
            self.assertIn(token,launcher)

    def test_spandrels_follow_the_inner_arch_curve(self):
        parts=P["plan"](LAYOUT)
        passages={p["id"]:p for p in LAYOUT["passages"]}
        for s in (p for p in parts if p["feature"]=="gallery-spandrel"):
            passage=passages[s["passage"]];axis=0 if passage["alongX"] else 1
            arches=[p for p in parts if p["passage"]==s["passage"] and p["feature"]=="gallery-arch"]
            arch=min(arches,key=lambda p:abs(p["center"][axis]-s["center"][axis]))
            radius=.60*arch["size"][0]
            lo=s["center"][axis]-s["size"][axis]/2-arch["center"][axis]
            hi=s["center"][axis]+s["size"][axis]/2-arch["center"][axis]
            near=max(0.,lo,-hi)
            curve=arch["center"][2]+.25*arch["size"][2]*math.sqrt(max(0.,1-(near/radius)**2))
            self.assertGreaterEqual(s["center"][2]-s["size"][2]/2,curve-.0001)

    def test_rejects_other_layouts(self):
        with self.assertRaises(ValueError):P["plan"]({"version":2})

if __name__=="__main__":unittest.main()
