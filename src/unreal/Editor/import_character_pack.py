"""Import generated alpha FBX files with one shared skeleton; fail on collisions."""
import hashlib
import json
import os
import runpy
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
pack="GeneratedSocialV2" if expanded else "GeneratedAlpha"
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
    options.set_editor_property("import_materials",False)
    options.set_editor_property("import_textures",False)
    options.set_editor_property("create_physics_asset",False)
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

look_source=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/character-materials.py"))
def assign_surface_materials(mesh,name,dest):
    source=look_source["palette"](name)
    seen=set();assigned=[]
    for slot in mesh.get_editor_property("materials"):
        imported=slot.get_editor_property("material_interface")
        labels=[str(slot.get_editor_property("material_slot_name")),str(slot.get_editor_property("imported_material_slot_name"))]
        if imported:labels.append(imported.get_name())
        label=look_source["slot_key"](labels,source)
        if label in seen:raise RuntimeError("Duplicate imported material slot")
        seen.add(label);style=source[label]
        base=unreal.load_asset("/Game/Generated/Materials/"+("M_Art2_Textile" if style["family"]=="Textile" else "M_MaskyrStudy"))
        if not base:raise RuntimeError("Generate materials before skeletal import")
        instance=tools.create_asset("MI_"+name+"_"+label,dest,unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
        if not instance:raise RuntimeError("Cannot create character material")
        unreal.MaterialEditingLibrary.set_material_instance_parent(instance,base)
        unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(instance,"Color",unreal.LinearColor(*style["color"]))
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(instance,"Roughness",style["roughness"])
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(instance,"Metallic",style["metallic"])
        if style["family"]=="Textile":unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(instance,"Tile",3.)
        if not assets.save_loaded_asset(instance,only_if_is_dirty=False):raise RuntimeError("Character material save failed")
        # Array elements are temporary copies; rebuilt structs are the only assignment that persists.
        assigned.append(unreal.SkeletalMaterial(material_interface=instance,material_slot_name=slot.get_editor_property("material_slot_name")))
    if not seen:raise RuntimeError("No character material slots")
    mesh.set_editor_property("materials",assigned)
    if any(s.get_editor_property("material_interface") is None for s in mesh.get_editor_property("materials")):
        raise RuntimeError("Character material assignment did not persist")
    if not assets.save_loaded_asset(mesh,only_if_is_dirty=False):raise RuntimeError("Character mesh save failed")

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
    if skeleton is None:
        skeleton=linked
        if not assets.save_loaded_asset(skeleton,only_if_is_dirty=False):raise RuntimeError("Skeleton save failed")
    if expanded:assign_surface_materials(mesh,name,meshroot+"/"+name)
    manifest["characters"][name]=record(mesh)
manifest["skeleton"]=skeleton.get_path_name()
for name in clips:
    asset=import_one(folder/("A_"+name+".fbx"),animroot,unreal.FBXImportType.FBXIT_ANIMATION,skeleton)
    if asset.get_editor_property("skeleton").get_path_name()!=skeleton.get_path_name() or not 0<asset.get_play_length()<=30:
        raise RuntimeError("Invalid animation: "+name)
    manifest["animations"][name]=record(asset)
source_root=Path(__file__).resolve().parents[3]/"art/characters"
source_files=[source_root/(name+".gltf") for name in characters]
if expanded:source_files.append(source_root/"social-motion.gltf")
report.write_text(json.dumps({"manifest":manifest,"artRevision":2,"sourceSha256":{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in source_files},"fbxSha256":{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in files}},indent=2),encoding="utf-8")
unreal.log("MASKYR_CHARACTER_PACK_IMPORTED")
