"""Check the painted hangings of the district's living rooms."""
import json
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=Path(os.environ.get("MASKYR_EXPORTED_DISTRICT") or ROOT/"scripts/fixtures/district-v3.json")
DATA=json.loads(LAYOUT.read_text(encoding="utf-8-sig"))
PLAN=runpy.run_path(str(ROOT/"scripts/district-room-ornaments.py"))["plan"]

class RoomOrnaments(unittest.TestCase):
    def test_every_living_room_is_painted(self):
        parts=PLAN(DATA)
        rooms={p["room"] for p in parts if p["feature"]=="cloth"}
        expected={f"loft-{r['surface']}" for r in DATA["lofts"]}
        expected.update(f"storey-{r['surface']}" for r in DATA["storeys"])
        # The palazzo hangs its own tapestries; only the second residence is left.
        expected.update(f"house-{floor}" for floor in (0,1))
        self.assertEqual(expected,rooms)

    def test_paint_is_flat_unique_and_does_not_collide(self):
        parts=PLAN(DATA)
        self.assertEqual(parts,PLAN(DATA))
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        # Paint replaces the floor boards and coffers that took about as many instances.
        self.assertLess(len(parts),30000)
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertGreater(min(p["size"]),0)
            self.assertLessEqual(p["size"][p["axis"]],.01)
            reach=(p["center"][p["axis"]]-p["plane"])*p["sign"]
            self.assertTrue(.06<reach<.1,p["name"])

if __name__=="__main__":unittest.main()
