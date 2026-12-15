"""Portable generated courtyard plan validation, no editor dependency."""
import importlib.util
from pathlib import Path
import unittest
spec=importlib.util.spec_from_file_location("layout",Path(__file__).with_name("unreal-layout.py"))
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)

def data():
    boxes=[(0,0,2.8,2.8,1.2),(-9.8,-4,2.6,3,5),(9.8,-4,2.6,3,5),
           (-9.8,4,2.6,3,5),(9.8,4,2.6,3,5),(-4.5,-7,2.4,1.4,1.1),(4.5,7,2.4,1.4,1.1),
           (-12,0,.4,20.4,2),(12,0,.4,20.4,2),(0,-10,24.4,.4,2),(0,10,24.4,.4,2)]
    return dict(version=1,map="hollow-courtyard-v1",obstacles=[dict(zip(("x","z","width","depth","height"),v)) for v in boxes],
                spawns=[dict(x=x,z=z) for x,z in [(0,5),(5,0),(0,-5),(-5,0)]])
class LayoutTests(unittest.TestCase):
    def test_cm_conversion_and_ground(self):
        plan=m.plan(data())
        self.assertEqual(len(plan["boxes"]),11)
        self.assertEqual(plan["boxes"][0],{"center":[0,0,60],"size":[280,280,120]})
        self.assertEqual(plan["spawns"][0],[0,500,110])
        self.assertEqual(plan["floor"]["center"],[0,0,-20])
        self.assertEqual(plan["floor"]["size"],[2440,2040,40])
    def test_invalid_nonfinite_duplicate_and_blocked_spawn(self):
        for changes in ({"x":float("nan")},{"height":0},{"width":True}):
            value=data();value["obstacles"][0].update(changes)
            with self.assertRaises(ValueError):m.plan(value)
        value=data();value["obstacles"][1]=value["obstacles"][0]
        with self.assertRaises(ValueError):m.plan(value)
        value=data();value["spawns"][0]={"x":0,"z":0}
        with self.assertRaises(ValueError):m.plan(value)
if __name__=="__main__":unittest.main()
