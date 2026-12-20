"""Portable launcher contract tests; no engine or multiplayer services."""
import importlib.util
import hashlib
import json
import tempfile
from pathlib import Path
import unittest

spec=importlib.util.spec_from_file_location("solo",Path(__file__).with_name("solo-training.py"))
solo=importlib.util.module_from_spec(spec);spec.loader.exec_module(solo)

class SoloLauncherTests(unittest.TestCase):
    def test_scoped_environment(self):
        source={"PATH":"test","MASKYR_CLIENT_TICKET":"old","MatchServer__Key":"secret","ConnectionStrings__Main":"secret","ASPNETCORE_URLS":"http://0.0.0.0:80"}
        env=solo.clean_environment(source)
        self.assertEqual({"PATH":"test"},env)
        self.assertEqual("old",source["MASKYR_CLIENT_TICKET"])
    def test_browser_fragment_not_query(self):
        url=solo.browser_url(8099,"e49d01b8-8ee8-48d0-bda9-61be3226300a","a"*64)
        self.assertTrue(url.startswith("http://127.0.0.1:8099/#"))
        self.assertNotIn("?",url)
    def test_unreal_command_uses_no_ticket(self):
        cmd=solo.editor_command(Path("UnrealEditor.exe"),Path("Maskyr.uproject"),"merchant",True,False)
        self.assertIn("-MaskyrSoloTraining",cmd)
        self.assertIn("-MaskyrSocialCatalog",cmd)
        self.assertIn("-MaskyrCharacter=merchant",cmd)
        self.assertIn("-MaskyrSkinned",cmd)
        self.assertIn("-nosound",cmd)
        self.assertFalse(any("ticket" in arg.lower() for arg in cmd))
    def test_v3_layout_evidence_accepts_bounded_counts(self):
        with tempfile.TemporaryDirectory() as directory:
            root=Path(directory)
            layout=root/"district.json"
            layout.write_text(json.dumps({"version":3,"map":"hollow-district-v3"}),encoding="utf-8")
            map_file=root/"HollowDistrictStudy.umap"
            map_file.touch()
            evidence={"layoutSha256":hashlib.sha256(layout.read_bytes()).hexdigest(),
                      "boxes":806,"links":645,"map":"/Game/Maskyr/Maps/HollowDistrictStudy"}
            self.assertTrue(solo.valid_layout_evidence(layout,evidence,map_file))
if __name__=="__main__":
    unittest.main()
