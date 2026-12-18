"""Guard the native asset naming contract across authoring, cooker and renderer."""
import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
class PackContractTests(unittest.TestCase):
    def test_revision_two_path(self):
        importer=(ROOT/"src/unreal/Editor/import_character_pack.py").read_text()
        renderer=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp").read_text()
        cooker=(ROOT/"src/unreal/Config/DefaultGame.ini").read_text()
        package=(ROOT/"scripts/package-maskyr.ps1").read_text()
        self.assertIn('pack="GeneratedSocialV2" if expanded',importer)
        self.assertIn('TEXT("GeneratedSocialV2")',renderer)
        for folder in ("Characters","Animations"):
            self.assertIn("/Game/Maskyr/"+folder+"/GeneratedSocialV2",cooker)
            self.assertIn("Maskyr/"+folder+"/GeneratedSocialV2'",package)
        self.assertIn("sourceSha256",importer)
        self.assertIn("sourceSha256",package)
if __name__=="__main__":unittest.main()
