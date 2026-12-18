"""Portable contract for original/licensed skeletal asset manifest."""
import importlib.util
from pathlib import Path
import unittest

spec=importlib.util.spec_from_file_location("skeletal",Path(__file__).with_name("unreal-skeletal.py"))
s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)

def record(name):
    return {"asset":"/Game/Maskyr/Characters/"+name+"."+name,"source":"Project authored","license":"Maskyr project owned"}

def manifest():
    return {"version":1,"skeleton":"/Game/Maskyr/Characters/Shared.Shared",
            "characters":{name:record("SK_"+name) for name in s.CHARACTERS},
            "animations":{name:record("A_"+name) for name in s.ANIMATIONS}}

class AssetManifestTests(unittest.TestCase):
    def test_exact_catalog(self):
        value=manifest()
        self.assertEqual(value,s.validate(value))
    def test_expanded_catalog_requires_all_eight_and_preserves_legacy(self):
        value=manifest()
        value["version"]=2
        with self.assertRaises(ValueError):s.validate(value)
        for name in ("merchant","scholar","artisan","pilgrim"):
            value["characters"][name]=record("SK_"+name)
        with self.assertRaises(ValueError):s.validate(value)
        for name in ("talk_idle","talk_walk"):
            value["animations"][name]=record("A_"+name)
        self.assertEqual(value,s.validate(value))
        value["version"]=1
        with self.assertRaises(ValueError):s.validate(value)
    def test_missing_provenance_duplicate_or_wrong_path(self):
        for bad in ({"asset":"/Game/Other/Unknown.Unknown","source":"author","license":"owned"},
                    {"asset":"/Game/Maskyr/Characters/SK_noble.SK_noble","source":"","license":"owned"},
                    {"asset":"/Game/Maskyr/Characters/../Secret.Secret","source":"author","license":"owned"}):
            value=manifest();value["characters"]["noble"]=bad
            with self.assertRaises(ValueError):s.validate(value)
        value=manifest();value["characters"]["phantom"]=value["characters"]["noble"]
        with self.assertRaises(ValueError):s.validate(value)
        value=manifest();del value["animations"]["strike"]
        with self.assertRaises(ValueError):s.validate(value)

if __name__=="__main__":
    unittest.main()
