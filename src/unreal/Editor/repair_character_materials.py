"""Idempotently bind existing character material instances to every skeletal mesh slot."""
import runpy
from pathlib import Path
import unreal

root=Path(__file__).resolve().parents[3]
look=runpy.run_path(str(root/"scripts/character-materials.py"))
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
base="/Game/Maskyr/Characters/GeneratedSocialV2/"
bound=0
for name in look["NAMES"]:
    mesh=unreal.load_asset(base+name+"/SK_"+name+"."+"SK_"+name)
    if not isinstance(mesh,unreal.SkeletalMesh):raise RuntimeError("Missing character mesh: "+name)
    palette=look["palette"](name)
    rebuilt=[]
    for slot in mesh.get_editor_property("materials"):
        slot_name=slot.get_editor_property("material_slot_name")
        label=look["slot_key"]([str(slot_name),str(slot.get_editor_property("imported_material_slot_name"))],palette)
        instance=unreal.load_asset(base+name+"/MI_"+name+"_"+label)
        if not isinstance(instance,unreal.MaterialInstanceConstant):raise RuntimeError("Missing character material: "+name+" "+label)
        rebuilt.append(unreal.SkeletalMaterial(material_interface=instance,material_slot_name=slot_name))
    mesh.set_editor_property("materials",rebuilt)
    if len(rebuilt)!=len(palette) or any(s.get_editor_property("material_interface") is None for s in mesh.get_editor_property("materials")):
        raise RuntimeError("Character material repair did not persist: "+name)
    if not assets.save_loaded_asset(mesh,only_if_is_dirty=False):raise RuntimeError("Character mesh save failed: "+name)
    bound+=len(rebuilt)
unreal.log("MASKYR_CHARACTER_MATERIALS_BOUND slots=%d"%bound)
