"""Check large wall ornaments across the inhabited district."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
DATA=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
PLAN=runpy.run_path(str(ROOT/"scripts/district-room-ornaments.py"))["plan"]

class RoomOrnaments(unittest.TestCase):
    def test_every_interior_has_a_large_wall_ornament(self):
        parts=PLAN(DATA)
        rooms={p["room"] for p in parts if p["feature"]=="field"}
        expected={f"shop-{r['block']}" for r in DATA["rooms"]}
        expected.update(f"loft-{r['surface']}" for r in DATA["lofts"])
        expected.update(f"storey-{r['surface']}" for r in DATA["storeys"])
        # The palazzo hangs its own tapestries; only the second residence is left.
        expected.update(f"palace-2-{floor}" for floor in (0,1))
        self.assertEqual(expected,rooms)

    def test_parts_are_shallow_supported_and_do_not_collide(self):
        parts=PLAN(DATA)
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        self.assertLess(len(parts),10000)
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertGreater(min(p["size"]),0)
            self.assertLessEqual(p["size"][p["axis"]],.16)
            self.assertIn(p["support"],range(len(DATA["boxes"])))

if __name__=="__main__":unittest.main()
