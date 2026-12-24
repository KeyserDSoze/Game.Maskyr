"""Checks the exported upper storeys and their visual stair dressing."""
import json
import math
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]

class StoreyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.layout=json.loads((ROOT/'scripts/fixtures/district-v3.json').read_text())

    def test_tall_blocks_have_connected_floors(self):
        for key in ("surfaces","links"):
            ids=[item["id"] for item in self.layout[key]]
            self.assertEqual(len(ids),len(set(ids)),key+" IDs must be unique")
        floors=self.layout['storeys']
        for loft in self.layout['lofts']:
            height=self.layout['buildings'][loft['block']]['height']
            group=sorted((f for f in floors if f['block']==loft['block']),key=lambda f:f['floor'])
            self.assertEqual(len(group),2 if height>=14 else 1 if height>=11.5 else 0)
            previous=loft['surface']
            for floor in group:
                self.assertGreaterEqual(floor['ceiling']-floor['floor'],2.7)
                links=self.layout['links']
                self.assertTrue(any(l['from']==previous and l['to']==floor['surface'] and l['kind']=='climb' for l in links))
                self.assertTrue(any(l['from']==floor['surface'] and l['to']==previous and l['kind']=='drop' for l in links))
                previous=floor['surface']

    def test_visual_stairs_cover_each_new_connection(self):
        planner=runpy.run_path(str(ROOT/'scripts/district-storeys.py'))
        parts=planner['plan'](self.layout)
        self.assertEqual(parts,planner['plan'](self.layout))
        self.assertEqual({p['surface'] for p in parts},{s['surface'] for s in self.layout['storeys']})
        self.assertTrue(all(not p['collision'] and min(p['size'])>0 for p in parts))

    def test_stair_paths_have_clearance_for_a_two_metre_body(self):
        # Match the conservative managed world's swept body bounds.
        def hits(a,b,box):
            low,high=0.,1.
            for axis,radius in enumerate((.4,.4,0)):
                c=box['center'][axis];s=box['size'][axis]
                lo=c-s/2-radius+(.0001 if axis<2 else -2+.0001)
                hi=c+s/2+radius-.0001
                delta=b[axis]-a[axis]
                if abs(delta)<1e-10:
                    if not lo<a[axis]<hi:return False
                else:
                    p,q=sorted(((lo-a[axis])/delta,(hi-a[axis])/delta))
                    low=max(low,p);high=min(high,q)
                    if low>high:return False
            return True
        for floor in self.layout['storeys']:
            up=next(l for l in self.layout['links'] if l['to']==floor['surface'] and l['kind']=='climb')
            points=[up['entry'],*up['path'],up['exit']]
            for a,b in zip(points,points[1:]):
                for index,box in enumerate(self.layout['boxes']):
                    self.assertFalse(hits(a,b,box),(floor['surface'],index,a,b))

    def test_stair_endpoints_have_full_foot_support(self):
        surfaces={s["id"]:s for s in self.layout["surfaces"]}
        for floor in self.layout["storeys"]:
            links=[l for l in self.layout["links"] if l["to"]==floor["surface"] or l["from"]==floor["surface"]]
            for link in links:
                for key in ("entry","exit"):
                    x,z,h=link[key]
                    self.assertTrue(any(abs(h-(b["center"][2]+b["size"][2]/2))<.001 and
                        abs(x-b["center"][0])+.4<=b["size"][0]/2+.001 and
                        abs(z-b["center"][1])+.4<=b["size"][1]/2+.001 for b in self.layout["boxes"]),
                        (floor["surface"],key))
                for key,ident in (("entry",link["from"]),("exit",link["to"])):
                    x,z,h=link[key];s=surfaces[ident]
                    self.assertTrue(s["minX"]<=x<=s["maxX"] and s["minZ"]<=z<=s["maxZ"] and
                                    abs(s["height"]-h)<.001,(ident,key))

    @unittest.skipUnless(os.environ.get("MASKYR_EXPORTED_DISTRICT"),"Managed export not supplied")
    def test_managed_export_matches_checked_in_fixture(self):
        exported=json.loads(Path(os.environ["MASKYR_EXPORTED_DISTRICT"]).read_text())
        def compare(a,b,path):
            if isinstance(a,dict):
                self.assertEqual(set(a),set(b),path)
                for key in a:compare(a[key],b[key],path+"."+key)
            elif isinstance(a,list):
                self.assertEqual(len(a),len(b),path)
                for i,(x,y) in enumerate(zip(a,b)):compare(x,y,f"{path}[{i}]")
            elif type(a) in (float,int) and type(b) in (float,int):
                self.assertTrue(math.isclose(a,b,rel_tol=1e-6,abs_tol=2e-5),f"{path}: {a} != {b}")
            else:self.assertEqual(a,b,path)
        # Windows split wall boxes and append surfaces and links. The original
        # geometry is checked separately by the managed baseline test.
        self.assertGreaterEqual(len(exported["boxes"]),len(self.layout["boxes"]))
        # Hang edges follow from the boxes; window balconies add more of them.
        self.assertGreaterEqual(len(exported["hangEdges"]),len(self.layout["hangEdges"]))
        # The baseline already holds the palazzo's authored windows.
        for key in ("surfaces","links","windows"):
            compare(self.layout[key],exported[key][:len(self.layout[key])],"district."+key)
        for key,value in self.layout.items():
            if key not in ("boxes","surfaces","links","windows","activities","hangEdges"):
                compare(value,exported[key],"district."+key)
        # Real window openings can change the side a table is used from, not how many are usable.
        self.assertEqual(len(self.layout["activities"]),len(exported["activities"]))

if __name__=='__main__': unittest.main()

