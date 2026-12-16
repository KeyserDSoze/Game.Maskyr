"""Import the explicitly selected Quaternius CC0 FBX modules for district presentation."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import unreal

root=Path(__file__).resolve().parents[3]
planner=runpy.run_path(str(root/"scripts/renaissance-map.py"))
folder=Path(os.environ["MASKYR_RENAISSANCE_FBX"]).resolve()
report=Path(os.environ["MASKYR_RENAISSANCE_REPORT"])
dest="/Game/Generated/RenaissanceKit"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
if assets.does_directory_exist(dest):
    raise RuntimeError("Preserve the existing Renaissance kit or clear generated graphics first")
if not folder.is_dir() or folder.is_symlink():
    raise RuntimeError("Renaissance source directory is invalid")
files=[folder/name for name in planner["asset_files"]()]
if len(files)!=len(set(files)) or any(not p.is_file() or p.is_symlink() or p.stat().st_size==0 for p in files):
    raise RuntimeError("Incomplete Quaternius Renaissance FBX selection")

tools=unreal.AssetToolsHelpers.get_asset_tools()
manifest={}
hashes={}
for path in files:
    task=unreal.AssetImportTask()
    options=unreal.FbxImportUI()
    options.set_editor_property("automated_import_should_detect_type",False)
    options.set_editor_property("mesh_type_to_import",unreal.FBXImportType.FBXIT_STATIC_MESH)
    options.set_editor_property("original_import_type",unreal.FBXImportType.FBXIT_STATIC_MESH)
    options.set_editor_property("import_mesh",True)
    options.set_editor_property("import_as_skeletal",False)
    options.set_editor_property("import_animations",False)
    options.set_editor_property("import_materials",False)
    options.set_editor_property("import_textures",False)
    options.set_editor_property("create_physics_asset",False)
    task.set_editor_property("filename",str(path))
    task.set_editor_property("destination_path",dest)
    task.set_editor_property("destination_name",path.stem)
    task.set_editor_property("automated",True)
    task.set_editor_property("replace_existing",False)
    task.set_editor_property("save",True)
    task.set_editor_property("factory",unreal.FbxFactory())
    task.set_editor_property("options",options)
    tools.import_asset_tasks([task])
    asset=unreal.load_asset(dest+"/"+path.stem+"."+path.stem)
    if not isinstance(asset,unreal.StaticMesh):
        raise RuntimeError("Expected imported static mesh missing: "+path.stem)
    manifest[path.name]=asset.get_path_name()
    hashes[path.name]=hashlib.sha256(path.read_bytes()).hexdigest()

pack=hashlib.sha256(json.dumps(hashes,sort_keys=True).encode()).hexdigest()[:16]
report.parent.mkdir(parents=True,exist_ok=True)
report.write_text(json.dumps({
    "version":1,"artRevision":6,"packId":pack,"plannerVersion":planner["VERSION"],
    "source":"https://quaternius.itch.io/medieval-village-megakit",
    "author":"Quaternius",
    "license":"CC0-1.0",
    "licenseEvidence":"https://creativecommons.org/publicdomain/zero/1.0/",
    "sourceDirectory":str(folder),"sourceSha256":hashes,"assets":manifest
},indent=2),encoding="utf-8")
unreal.log("MASKYR_RENAISSANCE_KIT_IMPORTED assets=%d pack=%s"%(len(manifest),pack))
