#!/usr/bin/env python3
"""The two hoists must hang clear of balconies, awnings, ledges and solid boxes."""
import json
import os
import pathlib
import runpy
import unittest

ROOT = pathlib.Path(__file__).resolve().parent
PLANS = ("district-facades.py", "piazza-dressing.py", "district-residential-details.py",
         "district-renaissance-detail.py", "district-gallery-arches.py", "district-room-ornaments.py",
         "district-palaces.py", "district-street-paving.py")


def overlaps(center, size, low, high):
    return all(center[i] + size[i] / 2 > low[i] and center[i] - size[i] / 2 < high[i] for i in range(3))


class PulleyClearance(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path = os.environ.get("MASKYR_EXPORTED_DISTRICT")
        cls.data = json.loads(pathlib.Path(path or ROOT / "fixtures/district-v3.json").read_text())
        cls.solids = [(b["center"], b["size"], "box") for b in cls.data["boxes"]]
        for name in PLANS:
            plan = runpy.run_path(str(ROOT / name))["plan"](cls.data)
            cls.solids += [(p["center"], p["size"], p["name"])
                           for p in (plan["parts"] if isinstance(plan, dict) else plan)]

    def blockers(self, low, high):
        return [name for center, size, name in self.solids if overlaps(center, size, low, high)]

    def test_rope_rider_and_counterweight_hang_in_free_air(self):
        self.assertEqual(2, len(self.data["pulleys"]))
        for pulley in self.data["pulleys"]:
            x, z, top, out = pulley["x"], pulley["z"], pulley["height"], pulley["outward"][1]
            # The counterweight hangs .45 m to the side the client draws it on.
            side = x - out * .45
            low = (min(x - .35, side - .2), z - .32, .15)
            high = (max(x + .35, side + .2), z + .32, top + 2.4)
            self.assertEqual([], self.blockers(low, high)[:5], f"pulley {pulley['id']}")

    def test_the_way_in_over_the_eaves_is_free(self):
        for pulley in self.data["pulleys"]:
            x, z, top, out = pulley["x"], pulley["z"], pulley["height"], pulley["outward"][1]
            # The wall is 1.5 m behind the foot and the landing .9 m beyond it.
            near, far = sorted((z, z - out * 2.4))
            low, high = (x - .3, near, top + .1), (x + .3, far, top + 1.8)
            self.assertEqual([], self.blockers(low, high)[:5], f"pulley {pulley['id']}")


if __name__ == "__main__":
    unittest.main()
