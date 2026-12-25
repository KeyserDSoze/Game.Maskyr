#!/usr/bin/env python3
"""The renderer is configured so that what the project asks for can actually run. No engine needed."""
import configparser
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src/unreal/Source/Maskyr"


def section(name):
    """The lines of one section of DefaultEngine.ini, which may repeat keys."""
    text = (ROOT / "src/unreal/Config/DefaultEngine.ini").read_text(encoding="utf-8-sig")
    found = re.search(r"^\[" + re.escape(name) + r"\]\s*$(.*?)(?=^\[|\Z)", text, re.M | re.S)
    return [line.strip() for line in found.group(1).splitlines() if line.strip()] if found else []


class RenderSettingsTests(unittest.TestCase):
    def test_lumen_has_what_it_needs(self):
        renderer = section("/Script/Engine.RendererSettings")
        self.assertIn("r.DynamicGlobalIlluminationMethod=1", renderer)
        # Without distance fields software Lumen traces nothing: no bounced light, black faces.
        self.assertIn("r.GenerateMeshDistanceFields=True", renderer)

    def test_windows_builds_for_directx_12_and_keeps_11_as_fallback(self):
        windows = section("/Script/WindowsTargetPlatform.WindowsTargetSettings")
        self.assertIn("DefaultGraphicsRHI=DefaultGraphicsRHI_DX12", windows)
        self.assertIn("+D3D12TargetedShaderFormats=PCD3D_SM6", windows)
        self.assertIn("+D3D11TargetedShaderFormats=PCD3D_SM5", windows)

    def test_high_and_epic_render_every_pixel(self):
        options = (SOURCE / "Private/MaskyrClientOptions.cpp").read_text(encoding="utf-8")
        preset = options.index("SetOverallScalabilityLevel(Options.Quality)")
        scale = options.index("SetResolutionScaleValueEx(Options.ResolutionScale())")
        self.assertLess(preset, scale, "the preset would put its own resolution back")
        self.assertLess(scale, options.index("ApplyNonResolutionSettings()"))


if __name__ == "__main__":
    unittest.main()
