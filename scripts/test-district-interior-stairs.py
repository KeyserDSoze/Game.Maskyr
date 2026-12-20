"""Check that visible first flights remain inside their authored buildings."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/'scripts/fixtures/district-v3.json').read_text())
PLANNER=runpy.run_path(str(ROOT/'scripts/district-interior-stairs.py'))

class InteriorStairTests(unittest.TestCase):
    def test_all_flights_are_inside_their_loft(self):
        parts=PLANNER['plan'](LAYOUT)
        self.assertEqual(parts,PLANNER['plan'](LAYOUT))
        self.assertEqual(len(parts),len({p['name'] for p in parts}))
        for loft in LAYOUT['lofts']:
            flight=[p for p in parts if p['surface']==loft['surface']]
            self.assertTrue(flight)
            for p in flight:
                # Project the rotated box onto the horizontal plane.
                pitch,yaw,_=map(math.radians,p['rotation'])
                a,b,c=p['size']
                ex=(abs(math.cos(pitch)*math.cos(yaw))*a+abs(math.sin(yaw))*b+abs(math.sin(pitch)*math.cos(yaw))*c)/2
                ez=(abs(math.cos(pitch)*math.sin(yaw))*a+abs(math.cos(yaw))*b+abs(math.sin(pitch)*math.sin(yaw))*c)/2
                x,z,_=p['center']
                self.assertGreaterEqual(x-ex,loft['min'][0]-.001,p['name'])
                self.assertLessEqual(x+ex,loft['max'][0]+.001,p['name'])
                self.assertGreaterEqual(z-ez,loft['min'][1]-.001,p['name'])
                self.assertLessEqual(z+ez,loft['max'][1]+.001,p['name'])
                self.assertFalse(p['collision'])

    def test_treads_follow_authored_ascent(self):
        parts=PLANNER['plan'](LAYOUT)
        for loft in LAYOUT['lofts']:
            treads=[p for p in parts if p['surface']==loft['surface'] and p['feature']=='tread']
            self.assertEqual(len(treads),18)
            for i,p in enumerate(treads):
                t=(i+.5)/18
                for axis in (0,1):
                    expected=loft['stairFrom'][axis]*(1-t)+loft['stairTo'][axis]*t
                    self.assertAlmostEqual(p['center'][axis],expected,places=5)
                self.assertAlmostEqual(p['center'][2]+p['size'][2]/2,loft['floor']*(i+1)/18,places=5)

    def test_no_imported_stair_mesh_is_placed_on_the_facade(self):
        kit=runpy.run_path(str(ROOT/'scripts/renaissance-map.py'))['plan'](LAYOUT)
        self.assertFalse(any(p['name'].endswith('_Stairs') for p in kit))
        editor=(ROOT/'src/unreal/Editor/dress_vertical.py').read_text()
        self.assertIn('interior_stair_parts',editor)
        self.assertIn('interiorStairSourceSha256',editor)

    def test_treads_and_posts_do_not_intersect_walls(self):
        for p in PLANNER['plan'](LAYOUT):
            if p['feature'] not in ('tread','riser','post','landing'):continue
            c,s=p['center'],p['size']
            for box in LAYOUT['boxes']:
                bc,bs=box['center'],box['size']
                # The first riser meets the ground and the landing meets the slab.
                if bc[2]+bs[2]/2<=.001:continue
                if p['feature']=='landing' and any(abs(bc[2]+bs[2]/2-l['floor'])<.001
                    for l in LAYOUT['lofts'] if l['surface']==p['surface']):continue
                overlap=all(abs(c[i]-bc[i])<(s[i]+bs[i])/2-.001 for i in range(3))
                self.assertFalse(overlap,p['name'])

    def test_invalid_direction_is_rejected(self):
        bad=dict(LAYOUT,lofts=[dict(LAYOUT['lofts'][0],normal=[1,1])])
        with self.assertRaises(ValueError):PLANNER['plan'](bad)

if __name__=='__main__':unittest.main()
