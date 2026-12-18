"""Portable acceptance checks for collision-free district instance grouping."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
B=runpy.run_path(str(ROOT/"scripts/district-batches.py"))
P=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())

class BatchTests(unittest.TestCase):
    def test_groups_preserve_every_visual_transform(self):
        parts=P["plan"](LAYOUT)
        groups=B["group"](parts)
        self.assertEqual(groups,B["group"](parts))
        flattened=[p for g in groups for p in g["parts"]]
        self.assertEqual(sorted(parts,key=lambda p:p["name"]),sorted(flattened,key=lambda p:p["name"]))
        self.assertLess(len(groups),120)
        self.assertGreater(len(groups),10)

    def test_groups_share_render_settings(self):
        parts=P["plan"](LAYOUT)
        for group in B["group"](parts):
            for part in group["parts"]:
                self.assertEqual(B["key"](part),group["key"])
                self.assertFalse(part["collision"])

    def test_collision_is_rejected(self):
        with self.assertRaises(ValueError):B["group"]([{"collision":True}])

if __name__=="__main__":
    unittest.main()
