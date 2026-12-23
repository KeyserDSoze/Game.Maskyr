import json
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
FACADE=runpy.run_path(str(ROOT/"scripts/district-facades.py"))

def layout():
    data=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
    b=data["buildings"][2]
    data["windows"]=[dict(id=1,block=2,surface=100,balcony=40000,
        x=(b["min"][0]+b["max"][0])/2,z=b["max"][1],floor=3.6,offset=2.6,normal=[0,1])]
    return data

class ResidentialDetails(unittest.TestCase):
    @unittest.skipUnless(os.environ.get("MASKYR_EXPORTED_DISTRICT"), "requires canonical export")
    def test_canonical_windows_are_open_in_the_facades(self):
        data=json.loads(Path(os.environ["MASKYR_EXPORTED_DISTRICT"]).read_text())
        windows=data["windows"]
        self.assertGreaterEqual(len(windows),6)
        self.assertTrue({0,1}.issubset({w["block"] for w in windows}))
        parts=FACADE["plan"](data)["parts"]
        for w in windows:
            side={(0,-1):"S",(0,1):"N",(-1,0):"W",(1,0):"E"}[tuple(w["normal"])]
            u=w["x"] if side in ("S","N") else w["z"]
            hole=[u-.75,u+.75,w["floor"]+.8,w["floor"]+2.9]
            for p in parts:
                if p["building"]==w["block"] and p["side"]==side:
                    self.assertFalse(FACADE["intersects"](p["rect"],hole),p["feature"])
        planner=runpy.run_path(str(ROOT/"scripts/district-residential-details.py"))
        self.assertGreaterEqual(len(planner["plan"](data)),len(windows)*10)

    def test_facade_does_not_cover_open_window(self):
        data=layout();w=data["windows"][0]
        parts=FACADE["plan"](data)["parts"]
        hole=[w["x"]-.75,w["x"]+.75,w["floor"]+.8,w["floor"]+2.9]
        for p in parts:
            if p["building"]==w["block"] and p["side"]=="N":
                self.assertFalse(FACADE["intersects"](p["rect"],hole),p["feature"])

    def test_window_frames_and_balconies_are_generated_without_collision(self):
        planner=runpy.run_path(str(ROOT/"scripts/district-residential-details.py"))
        parts=planner["plan"](layout())
        self.assertTrue(any(p["feature"]=="window-frame" for p in parts))
        self.assertTrue(any(p["feature"]=="balcony-rail" for p in parts))
        self.assertTrue(all(p["collision"] is False for p in parts))

if __name__=="__main__":
    unittest.main()
