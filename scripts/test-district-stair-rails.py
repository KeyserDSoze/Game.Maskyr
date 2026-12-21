"""Check decorative stair rails against the authored upper-storey flights."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())

class StairRailTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.planner=runpy.run_path(str(ROOT/"scripts/district-stair-rails.py"))
        cls.parts=cls.planner["plan"](LAYOUT)

    def test_deterministic_bounded_and_both_sides(self):
        self.assertEqual(self.parts,self.planner["plan"](LAYOUT))
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertLess(len(self.parts),1000)
        self.assertTrue(all(not p["collision"] and min(p["size"])>0 for p in self.parts))
        for floor in LAYOUT["storeys"]:
            rails=[p for p in self.parts if p["surface"]==floor["surface"]]
            self.assertEqual({p["side"] for p in rails},{-1,1})
            self.assertTrue({"post","rail","midrail","base"} <= {p["feature"] for p in rails})

    def test_posts_sit_on_treads_and_leave_the_middle_clear(self):
        for floor in LAYOUT["storeys"]:
            link=next(l for l in LAYOUT["links"] if l["to"]==floor["surface"] and l["kind"]=="climb")
            a,b=link["path"][1:3]
            nx,nz=((b[i]-a[i])/math.dist(a[:2],b[:2]) for i in (0,1))
            tx,tz=-nz,nx
            for p in self.parts:
                if p["surface"]!=floor["surface"] or p["feature"]!="base":continue
                x,z,h=p["center"]
                across=(x-a[0])*tx+(z-a[1])*tz
                self.assertAlmostEqual(abs(across),1.14,places=5)
                along=((x-a[0])*nx+(z-a[1])*nz)/math.dist(a[:2],b[:2])
                step=min(17,max(0,int(along*18)))
                top=floor["floor"]-3.6+3.6*(step+1)/18
                self.assertAlmostEqual(h-p["size"][2]/2,top,places=5)

    def test_rejects_wrong_layout(self):
        with self.assertRaises(ValueError):self.planner["plan"]({"version":2})

    def test_parts_clear_canonical_geometry(self):
        for p in self.parts:
            c,s=p["center"],p["size"]
            pitch,yaw,_=map(math.radians,p["rotation"])
            u=(math.cos(pitch)*math.cos(yaw),math.cos(pitch)*math.sin(yaw),math.sin(pitch))
            v=(-math.sin(yaw),math.cos(yaw),0)
            w=(-math.sin(pitch)*math.cos(yaw),-math.sin(pitch)*math.sin(yaw),math.cos(pitch))
            extent=[(abs(u[i])*s[0]+abs(v[i])*s[1]+abs(w[i])*s[2])/2 for i in range(3)]
            for box in LAYOUT["boxes"]:
                overlaps=all(abs(c[i]-box["center"][i])<extent[i]+box["size"][i]/2-.001 for i in range(3))
                self.assertFalse(overlaps,p["name"])

    def test_native_dressing_and_evidence_are_connected(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        for token in ("district-stair-rails.py","stairRailSourceSha256","stairRailInstances","rail_parts"):
            self.assertIn(token,editor)
        self.assertIn("stairRailSourceSha256",launcher)

if __name__=="__main__":unittest.main()
