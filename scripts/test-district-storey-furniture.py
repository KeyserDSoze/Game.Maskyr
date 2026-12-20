"""Check upper-storey furniture against its collision and stair routes."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
DATA=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
PLAN=runpy.run_path(str(ROOT/"scripts/district-storey-furniture.py"))["plan"]
HIDDEN=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))["hidden_canonical_box"]

class StoreyFurnitureTests(unittest.TestCase):
    def test_every_storey_has_detailed_furniture_and_matching_collision(self):
        parts=PLAN(DATA)
        self.assertEqual(parts,PLAN(DATA))
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        for floor in DATA["storeys"]:
            items=[f for f in DATA["storeyFurniture"] if f["surface"]==floor["surface"]]
            self.assertGreaterEqual(len(items),3)
            for item in items:
                box=next(b for b in DATA["boxes"] if b["center"]==item["center"] and b["size"]==item["size"])
                self.assertTrue(HIDDEN(box,DATA,False))
                prefix=f"Maskyr_City_StoreyFurniture_{item['surface']}_"
                self.assertTrue(any(p["name"].startswith(prefix) for p in parts))
        self.assertTrue(all(not p["collision"] for p in parts))

    def test_furniture_keeps_stairs_and_openings_clear(self):
        for item in DATA["storeyFurniture"]:
            c,s=item["center"],item["size"]
            for link in DATA["links"]:
                if item["surface"] not in (link["from"],link["to"]):continue
                points=[link["entry"],*link["path"]]
                for a,b in zip(points,points[1:]):
                    low,high=0.,1.
                    for i,r in enumerate((.4,.4,0)):
                        lo=c[i]-s[i]/2-r-(2 if i==2 else 0)+.0001
                        hi=c[i]+s[i]/2+r-.0001
                        delta=b[i]-a[i]
                        if abs(delta)<1e-10:
                            if not lo<a[i]<hi:low,high=1,0;break
                        else:
                            t,u=sorted(((lo-a[i])/delta,(hi-a[i])/delta))
                            low=max(low,t);high=min(high,u)
                    self.assertGreater(low,high,(item["surface"],link["id"]))

if __name__=="__main__":unittest.main()
