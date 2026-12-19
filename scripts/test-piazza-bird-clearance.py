"""Check the entire cosmetic bird travel disks against authored district geometry."""
import json
import math
from pathlib import Path
import re
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
HEADER=(ROOT/"src/unreal/Source/Maskyr/Public/MaskyrPiazzaBirds.h").read_text()
DRESS=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))

def anchors():
    block=HEADER.split("Anchors{{",1)[1].split("}}",1)[0]
    return [tuple(map(float,p)) for p in re.findall(r"\{(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)\}",block)]

def clearance(x,y,cx,cy,w,d):
    return math.hypot(max(abs(x-cx)-w/2,0),max(abs(y-cy)-d/2,0))

class BirdClearanceTests(unittest.TestCase):
    def test_anchors_and_full_travel_disks_clear_geometry(self):
        sites=anchors()
        self.assertEqual(len(sites),10)
        parts=DRESS["plan"](LAYOUT)
        for i,(x,y) in enumerate(sites):
            self.assertLess(abs(x),15)
            self.assertLess(abs(y),17)
            for xx,yy in sites[i+1:]:
                self.assertGreater(math.hypot(x-xx,y-yy),2.8)
            # Canonical collision volumes above the ground.
            for box in LAYOUT["boxes"]:
                (cx,cy,cz),(w,d,h)=box["center"],box["size"]
                if cz+h/2<=.1 or cz-h/2>1.3:continue
                self.assertGreaterEqual(clearance(x,y,cx,cy,w,d),1.4,(i,box))
            # Visual furniture extends beyond some canonical prop footprints.
            for part in parts:
                if part["feature"] not in ("planter","lamp-post","speaker-platform","market-stall"):continue
                (cx,cy,cz),(w,d,h)=part["center"],part["size"]
                if cz-h/2>1.3:continue
                a=math.radians(part["rotation"][1])
                w,d=abs(w*math.cos(a))+abs(d*math.sin(a)),abs(w*math.sin(a))+abs(d*math.cos(a))
                self.assertGreaterEqual(clearance(x,y,cx,cy,w,d),1.4,(i,part["name"]))

if __name__=="__main__":unittest.main()
