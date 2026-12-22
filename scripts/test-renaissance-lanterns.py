"""Check the shape and lighting of every authored district lantern."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/'scripts/fixtures/district-v3.json').read_text())
LANTERNS=runpy.run_path(str(ROOT/'scripts/renaissance-lanterns.py'))
PIAZZA=runpy.run_path(str(ROOT/'scripts/piazza-dressing.py'))
UPPER=runpy.run_path(str(ROOT/'scripts/district-upper-interiors.py'))
LIGHTS=runpy.run_path(str(ROOT/'scripts/district-lighting.py'))

class RenaissanceLanternTests(unittest.TestCase):
    def test_every_lantern_has_a_flame_and_iron_cage(self):
        for parts in (PIAZZA['plan'](LAYOUT),UPPER['fixtures'](LAYOUT)):
            flames=[p for p in parts if p['tone']=='LanternGlass']
            self.assertTrue(flames)
            by_name={p['name']:p for p in parts}
            for p in flames:
                self.assertEqual(p['shape'],'Cone')
                for side in ('_cage0','_cage1','_cage2','_cage3'):
                    self.assertEqual(by_name[p['name']+side]['tone'],'Iron')
                self.assertFalse(p['collision'])

    def test_local_lights_are_amber_and_bounded(self):
        for kind in ('street-light','interior-light','loft-light'):
            p=LIGHTS['lantern'](kind)
            r,g,b=p['color']
            self.assertGreater(r,g)
            self.assertGreater(g,b)
            self.assertLessEqual(b,110)
            self.assertTrue(p['shadows'])
            self.assertEqual(p['units'],'Lumens')

if __name__=='__main__':unittest.main()
