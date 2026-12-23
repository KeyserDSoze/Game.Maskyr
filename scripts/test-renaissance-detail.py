import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]

class RenaissanceDetailTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data=json.loads((ROOT/'scripts/fixtures/district-v3.json').read_text())
        cls.planner=runpy.run_path(str(ROOT/'scripts/district-renaissance-detail.py'))
        cls.stairs=runpy.run_path(str(ROOT/'scripts/district-storeys.py'))['plan']
        cls.parts=cls.planner['plan'](cls.data)+cls.stairs(cls.data)

    def test_details_are_deterministic_and_non_colliding(self):
        self.assertEqual(self.parts,self.planner['plan'](self.data)+type(self).stairs(self.data))
        self.assertEqual(len(self.parts),len({p['name'] for p in self.parts}))
        self.assertTrue(all(not p['collision'] and min(p['size'])>0 for p in self.parts))
        self.assertEqual({p['feature'] for p in self.parts},
            {'column-base','column-flute','column-capital','frieze','frieze-rosette','frieze-boss',
             'stair-tread','stair-riser','stair-runner','ceiling-beam','wall-cornice'})

    def test_runners_follow_the_selected_stair_flights(self):
        for floor in self.data['storeys']:
            runners=[p for p in self.parts if p.get('surface')==floor['surface'] and p['feature']=='stair-runner']
            self.assertEqual(len(runners),18 if floor['surface']%3==1 else 0)
            for p in runners:
                self.assertLessEqual(p['center'][2]+p['size'][2]/2,floor['floor']+.03)

    def test_piazza_rosettes_are_attached_to_the_architraves(self):
        bands=[p for p in self.parts if p['feature']=='frieze']
        motifs=[p for p in self.parts if p['feature'] in ('frieze-rosette','frieze-boss')]
        self.assertGreater(len(motifs),40)
        for p in motifs:
            x,y,z=p['center'];sx,sy,sz=p['size']
            self.assertTrue(any(abs(x-b['center'][0])+sx*.71<=b['size'][0]/2 and
                abs(abs(y)-17.5)<.47 and abs(y-b['center'][1])<.06 and
                abs(z-b['center'][2])+sz*.71<=b['size'][2]/2+.001 for b in bands),p['name'])

    def test_stair_treads_match_each_storey_rise(self):
        for floor in self.data['storeys']:
            steps=[p for p in self.parts if p.get('surface')==floor['surface'] and p['feature']=='stair-tread']
            self.assertEqual(len(steps),18)
            self.assertAlmostEqual(max(p['center'][2]+p['size'][2]/2 for p in steps),floor['floor'],places=4)

    def test_arcade_details_stay_close_to_existing_columns(self):
        columns=[b['center'] for b in self.data['boxes'] if all(abs(a-v)<.01 for a,v in zip(b['size'],(.8,.8,4.5)))]
        details=[p for p in self.parts if p['feature'].startswith('column-')]
        self.assertEqual(len(columns),16)
        for p in details:
            x,z,_=p['center']
            self.assertTrue(any(abs(x-c[0])<.6 and abs(z-c[1])<.6 for c in columns))

    def test_ceiling_beams_and_cornices_stay_in_their_storey(self):
        for floor in self.data['storeys']:
            details=[p for p in self.parts if p.get('surface')==floor['surface'] and
                     p['feature'] in ('ceiling-beam','wall-cornice')]
            self.assertTrue(details)
            for p in details:
                self.assertGreater(p['center'][2]-p['size'][2]/2,floor['floor']+2.2)
                self.assertLessEqual(p['center'][2]+p['size'][2]/2,floor['ceiling']+.001)

if __name__=='__main__':unittest.main()

