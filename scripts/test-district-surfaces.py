"""Portable acceptance tests for the district surface upgrade."""
import hashlib
import json
from pathlib import Path
import runpy
import tempfile
import unittest

S = runpy.run_path(str(Path(__file__).with_name("district-surfaces.py")))

class DistrictSurfaceTests(unittest.TestCase):
    def test_periodic_masonry_with_mortar_and_distinct_paving(self):
        for kind in S["KINDS"]:
            for x,y in ((0,0),(7,19),(255,255),(-1,32)):
                h = S["height"](kind,x,y)
                self.assertAlmostEqual(h,S["height"](kind,x+256,y),8)
                self.assertAlmostEqual(h,S["height"](kind,x,y+256),8)
            values = [S["height"](kind,x,19+(x//32)%3) for x in range(256)]
            self.assertGreater(max(values)-min(values),.3)
        self.assertNotEqual(S["height"]("Paving",19,37),S["height"]("Masonry",19,37))

    def test_surface_scale(self):
        self.assertEqual(S["surface_plan"](0,[80,60,.4]),("Paving",40.0))
        self.assertEqual(S["surface_plan"](6,[.2,8,6]),("Masonry",4.0))
        self.assertEqual(S["surface_plan"](12,[2.8,8,.2]),("Roofing",4.0))
        for bad in ([0,1,1],[1,2,float("nan")],[1,2]):
            with self.assertRaises(ValueError): S["surface_plan"](5,bad)

    def test_original_pack_deterministic(self):
        with tempfile.TemporaryDirectory() as a,tempfile.TemporaryDirectory() as b:
            first, evidence = S["prepare"](Path(a))
            second, other = S["prepare"](Path(b))
            self.assertEqual(evidence,other)
            self.assertEqual(len(first),9)
            self.assertEqual({k:p.read_bytes() for k,p in first.items()},
                             {k:p.read_bytes() for k,p in second.items()})
            self.assertEqual(evidence["origin"],"original")

    def test_local_cc0_manifest_and_tamper(self):
        with tempfile.TemporaryDirectory() as temp:
            root=Path(temp)
            files,evidence=S["prepare"](root/"original")
            local=root/"local";local.mkdir()
            entries={}
            for key,source in files.items():
                target=local/(key+".png");target.write_bytes(source.read_bytes())
                entries[key]={"file":target.name,"sha256":hashlib.sha256(target.read_bytes()).hexdigest()}
            doc={"version":1,"license":"CC0-1.0","author":"Test author",
                 "source":"https://example.org/asset","licenseEvidence":"https://example.org/license","files":entries}
            manifest=local/"manifest.json";manifest.write_text(json.dumps(doc))
            # Explicit opt-in; every channel is pinned by content.
            _, accepted=S["prepare"](root/"valid",manifest)
            self.assertEqual(accepted["origin"],"local-cc0")
            for key,value in (("license","unknown"),("source","file:///tmp/x")):
                manifest.write_text(json.dumps({**doc,key:value}))
                with self.assertRaises(ValueError): S["prepare"](root/"invalid",manifest)
            manifest.write_text(json.dumps(doc))
            entries["PavingColor"]["file"]="../original/PavingColor.png"
            manifest.write_text(json.dumps(doc))
            with self.assertRaises(ValueError): S["prepare"](root/"invalid",manifest)
            entries["PavingColor"]["file"]="PavingColor.png"
            manifest.write_text(json.dumps(doc))
            (local/"PavingColor.png").write_bytes(b"tamper")
            with self.assertRaises(ValueError): S["prepare"](root/"invalid",manifest)

if __name__=="__main__": unittest.main()
