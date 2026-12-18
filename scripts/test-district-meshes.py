"""Geometry contracts for the original fountain and market canvas."""
from pathlib import Path
import math
import runpy
import unittest

M=runpy.run_path(str(Path(__file__).with_name("district-meshes.py")))

class DistrictMeshTests(unittest.TestCase):
    def test_meshes_are_deterministic_and_well_formed(self):
        meshes=M["build"]()
        self.assertEqual(meshes,M["build"]())
        self.assertEqual(set(meshes),{"FountainStone","FountainTrim","CanvasPrimary","CanvasSecondary","ArchStone","ArchGlass","WindowFoliage","WindowFlowers"})
        for mesh in meshes.values():
            vertices,faces=mesh["vertices"],mesh["faces"]
            self.assertTrue(vertices and faces)
            self.assertTrue(all(math.isfinite(v) for p in vertices for v in p))
            self.assertTrue(all(len(f) in (3,4) and len(set(f))==len(f)
                                and all(0<=i<len(vertices) for i in f) for f in faces))
            self.assertEqual(len(faces),len(mesh["smooth"]))

    def test_fountain_fits_the_existing_basin_and_exposes_water(self):
        stone=M["build"]()["FountainStone"]["vertices"]
        self.assertLessEqual(max(math.hypot(x,y) for x,y,z in stone),2.81)
        self.assertGreater(max(z for x,y,z in stone),3.9)
        self.assertTrue(any(1.45<math.hypot(x,y)<1.9 and .9<z<1.1 for x,y,z in stone))
        self.assertFalse(any(.9<math.hypot(x,y)<1.4 and .81<z<1.1 for x,y,z in stone))

    def test_basin_medallions_stand_vertically_on_the_outer_wall(self):
        trim=M["build"]()["FountainTrim"]["vertices"]
        self.assertGreater(max(z for x,y,z in trim)-min(z for x,y,z in trim),.28)
        self.assertLess(max(math.hypot(x,y) for x,y,z in trim),1.85)

    def test_arch_profile_matches_the_window_spring(self):
        meshes=M["build"]()
        stone=meshes["ArchStone"]["vertices"];glass=meshes["ArchGlass"]["vertices"]
        self.assertAlmostEqual(max(abs(x) for x,y,z in stone),.78,places=3)
        self.assertAlmostEqual(max(z for x,y,z in stone),.46,places=3)
        self.assertAlmostEqual(max(abs(x) for x,y,z in glass),.60,places=3)
        self.assertAlmostEqual(max(z for x,y,z in glass),.25,places=3)
        self.assertEqual(min(z for x,y,z in glass),0)

    def test_window_plants_have_curved_leaves_and_flowers_within_planter(self):
        meshes=M["build"]()
        leaves=meshes["WindowFoliage"]["vertices"];flowers=meshes["WindowFlowers"]["vertices"]
        self.assertGreater(len(leaves),500)
        self.assertTrue(flowers)
        for x,y,z in leaves+flowers:
            self.assertLessEqual(abs(x),.86)
            self.assertLessEqual(abs(y),.27)
            self.assertTrue(-.015<=z<=.52)

    def test_canvas_panels_sag_and_have_hanging_edges(self):
        meshes=M["build"]()
        a,b=meshes["CanvasPrimary"]["vertices"],meshes["CanvasSecondary"]["vertices"]
        self.assertTrue(a and b)
        self.assertLess(min(z for x,y,z in a+b),2.25)
        self.assertGreater(max(z for x,y,z in a+b),2.5)
        self.assertLessEqual(max(abs(x) for x,y,z in a+b),1.5)
        self.assertLessEqual(max(abs(y) for x,y,z in a+b),.85)

if __name__=="__main__":
    unittest.main()
