"""Import generated alpha FBX files with one shared skeleton; fail on collisions."""
import hashlib
import json
import os
from pathlib import Path
import unreal

folder=Path(os.environ["MASKYR_CHARACTER_FBX"])
report=Path(os.environ["MASKYR_CHARACTER_REPORT"])
characters=("noble","alchemist","mercenary","phantom")
expanded=os.environ.get("MASKYR_CHARACTER_CATALOG")=="social-v2"
if expanded:characters+=("merchant","scholar","artisan","pilgrim")
clips=("idle","walk","run","strike","hit","down","respawn","parry","climb","jump","stun")
if expanded:clips+=("talk_idle","talk_walk")
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
tools=unreal.AssetToolsHelpers.get_asset_tools()
pack="GeneratedSocial" if expanded else "GeneratedAlpha"
meshroot="/Game/Maskyr/Characters/"+pack
animroot="/Game/Maskyr/Animations/"+pack
if assets.does_directory_exist(meshroot) or assets.does_directory_exist(animroot):
    raise RuntimeError("Preserve existing character assets; use a clean generated-alpha directory")
files=[folder/("SK_"+name+".fbx") for name in characters]+[folder/("A_"+name+".fbx") for name in clips]
if any(not p.is_file() or p.stat().st_size==0 for p in files):
    raise RuntimeError("Incomplete FBX pack")

def import_one(path,dest,kind,skeleton=None):
    task=unreal.AssetImportTask()
    options=unreal.FbxImportUI()
    mesh=kind==unreal.FBXImportType.FBXIT_SKELETAL_MESH
    options.set_editor_property("automated_import_should_detect_type",False)
    options.set_editor_property("mesh_type_to_import",kind)
    options.set_editor_property("original_import_type",kind)
    options.set_editor_property("import_mesh",mesh)
    options.set_editor_property("import_as_skeletal",True)
    options.set_editor_property("import_animations",not mesh)
    options.set_editor_property("import_materials",mesh)
    options.set_editor_property("import_textures",False)
    if skeleton:options.set_editor_property("skeleton",skeleton)
    task.set_editor_property("filename",str(path))
    task.set_editor_property("destination_path",dest)
    task.set_editor_property("destination_name",path.stem)
    task.set_editor_property("automated",True)
    task.set_editor_property("replace_existing",False)
    task.set_editor_property("save",True)
    task.set_editor_property("factory",unreal.FbxFactory())
    task.set_editor_property("options",options)
    tools.import_asset_tasks([task])
    expected=dest+"/"+path.stem+"."+path.stem
    result=unreal.load_asset(expected)
    if not isinstance(result,unreal.SkeletalMesh if mesh else unreal.AnimSequence):
        raise RuntimeError("Expected imported asset missing: "+expected)
    return result

skeleton=None
manifest={"version":2 if expanded else 1,"skeleton":"","characters":{},"animations":{}}
def record(asset):
    return {"asset":asset.get_path_name(),"source":"Maskyr art/characters original glTF generator; FBX conversion",
            "license":"Project-authored; repository licensing applies"}
for name in characters:
    mesh=import_one(folder/("SK_"+name+".fbx"),meshroot+"/"+name,unreal.FBXImportType.FBXIT_SKELETAL_MESH,skeleton)
    linked=mesh.get_editor_property("skeleton")
    if not isinstance(linked,unreal.Skeleton):raise RuntimeError("Missing skeleton")
    if skeleton and linked.get_path_name()!=skeleton.get_path_name():raise RuntimeError("Rig mismatch")
    skeleton=linked
    manifest["characters"][name]=record(mesh)
manifest["skeleton"]=skeleton.get_path_name()
for name in clips:
    asset=import_one(folder/("A_"+name+".fbx"),animroot,unreal.FBXImportType.FBXIT_ANIMATION,skeleton)
    if asset.get_editor_property("skeleton").get_path_name()!=skeleton.get_path_name() or not 0<asset.get_play_length()<=30:
        raise RuntimeError("Invalid animation: "+name)
    manifest["animations"][name]=record(asset)
report.write_text(json.dumps({"manifest":manifest,"artRevision":2,"fbxSha256":{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in files}},indent=2),encoding="utf-8")
unreal.log("MASKYR_CHARACTER_PACK_IMPORTED")
