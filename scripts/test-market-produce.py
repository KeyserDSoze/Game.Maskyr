"""Produce must be readable in groups and remain on the existing counters."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
DRESS=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))

class ProduceTests(unittest.TestCase):
    def test_grouped_fruit_and_baskets(self):
        parts=DRESS["plan"](LAYOUT)
        fruit=[p for p in parts if p["feature"]=="market-fruit"]
        baskets=[p for p in parts if p["feature"]=="market-basket"]
        self.assertEqual(len(fruit),42)
        self.assertEqual(len(baskets),3)
        self.assertEqual({p["tone"] for p in fruit},{"Ochre","Terracotta","Sage"})
        self.assertTrue(all(p["shape"]=="Sphere" and not p["collision"] for p in fruit))
        self.assertTrue(all(.14<=max(p["size"])<=.25 for p in fruit))
        stalls=sorted((p for p in LAYOUT["props"] if p["kind"]=="stall"),key=lambda p:p["id"])
        for p in fruit:
            x,y,z=p["center"]
            # The first and fourth stalls carry the fruit, with counters aligned to their long axis.
            def inside(s):
                dx,dy=x-s["x"],y-s["z"]
                if s["size"][1]>s["size"][0]:dx,dy=dy,-dx
                return abs(dx)+p["size"][0]/2<=1.3 and abs(dy)+p["size"][1]/2<=.8
            self.assertTrue(any(inside(stalls[i]) for i in (0,3)))
            self.assertTrue(1.05<z<1.8)
        self.assertLessEqual(len(parts),12000)

if __name__=="__main__":unittest.main()
