"""Versioned original surface materials and textures."""
import runpy
import tempfile
from pathlib import Path
import unreal

source=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/art-surfaces.py"))
graph=runpy.run_path(str(Path(__file__).with_name("surface_material_graph.py")))
with tempfile.TemporaryDirectory() as work:
    graph["ensure_surface_materials"](source["generate"](work),source["KINDS"],"Art2_")
unreal.log("MASKYR_ART2_SURFACES_GENERATED")
