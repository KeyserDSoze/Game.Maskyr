#!/usr/bin/env python3
"""The client must not need what only the old district's dressing makes. No engine needed."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CLIENT = (ROOT / "src/unreal/Source/Maskyr/Private/MaskyrVerticalClient.cpp").read_text(encoding="utf-8")


class PiazzaClientAssetTests(unittest.TestCase):
    def test_the_piazza_dressing_does_not_make_the_old_window_materials(self):
        dressing = (ROOT / "src/unreal/Editor/dress_piazza.py").read_text(encoding="utf-8")
        self.assertNotIn("MI_Dress_", dressing)

    def test_a_map_without_windows_asks_for_no_window_material(self):
        # The piazza exports "windows": []; the materials exist only after dress_vertical.py.
        guard = re.search(r'TryGetArrayField\(TEXT\("windows"\),Windows\)([^\n{]*)\)\s*\{', CLIENT)
        self.assertIsNotNone(guard, "window block not found")
        self.assertIn("!Windows->IsEmpty()", guard.group(1))

    def test_a_refused_map_says_which_part(self):
        self.assertIn("Maskyr map refused at", CLIENT)


if __name__ == "__main__":
    unittest.main()
