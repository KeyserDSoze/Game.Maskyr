"""The client may only ask the current map for materials that map has (#321, #347)."""
import json
import os
from pathlib import Path
import re
import runpy
import subprocess
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
CLIENT=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text(encoding="utf-8")
PLANNER=runpy.run_path(str(ROOT/"scripts/pavone-dressing.py"))
ASKS=re.compile(r'FixtureMaterial\(TEXT\("(\w+)"\),TEXT\("(\w+)"\)')


def export():
    path=os.environ.get("MASKYR_PIAZZA_LAYOUT")
    if path:return Path(path)
    path=Path(tempfile.mkdtemp())/"piazza.json"
    subprocess.run(["dotnet","run","--project",str(ROOT/"src/tools/MatchHarness"),"-c","Release","--",
                    "--vertical-layout-piazza",str(path)],check=True,capture_output=True)
    return path


class ClientMaterialTests(unittest.TestCase):
    def helper(self):
        start=CLIENT.find("UMaterialInterface* AMaskyrPracticeView::FixtureMaterial(")
        self.assertGreaterEqual(start,0,"the client needs one place that finds a fixture's material")
        return CLIENT[start:CLIENT.index("\n}\n",start)]

    def test_no_other_code_asks_for_the_districts_materials(self):
        rest=CLIENT.replace(self.helper(),"")
        # The district's daylight pane is only looked for on the district, which makes it.
        asked=[n for n in re.findall(r"/Game/Generated/Materials/MI_Dress_(\w+)",rest) if n!="WindowDaylight"]
        self.assertEqual(asked,[])

    def test_a_plain_material_is_always_there(self):
        self.assertIn("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy",self.helper())

    def test_the_piazza_dressing_makes_what_the_client_asks_it_for(self):
        asked=ASKS.findall(CLIENT)
        self.assertGreaterEqual(len(asked),4)
        data=json.loads(export().read_text(encoding="utf-8"))
        used={p["tone"] for p in PLANNER["plan"](data)["parts"]}
        for _,tone in asked:
            with self.subTest(tone=tone):
                self.assertIn(tone,used,"dress_piazza only saves the materials its parts use")
                self.assertNotIn(PLANNER["TONES"][tone][0],("Masonry","Plaster","Paving","Roofing"),
                                 "a tiled material is not saved as _1")


if __name__=="__main__":unittest.main()
