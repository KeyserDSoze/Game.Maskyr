"""Apply surface dressing to a previously generated canonical map; no gameplay collision."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import unreal

root=Path(__file__).resolve().parents[3]
source=root/"scripts/district-dressing.py"
planner=runpy.run_path(str(source))
raw=Path(os.environ["MASKYR_VERTICAL_LAYOUT"]).read_bytes()
data=json.loads(raw)
parts=planner["plan"](data)
report=Path(os.environ["MASKYR_DRESS_REPORT"])
geometry=json.loads(Path(os.environ["MASKYR_VERTICAL_REPORT"]).read_text(encoding="utf-8-sig"))
digest=hashlib.sha256(raw).hexdigest()
if geometry.get("layoutSha256")!=digest or geometry.get("boxes")!=33 or geometry.get("links")!=16:
    raise RuntimeError("Canonical geometry evidence mismatch")
level=unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors=unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
if not level.load_level("/Game/Maskyr/Maps/HollowDistrictStudy"):
    raise RuntimeError("Generated map unavailable")
existing=actors.get_all_level_actors()
canonical=[a for a in existing if a.get_actor_label().startswith("Maskyr_Vertical_Box_")]
if len(canonical)!=33:raise RuntimeError("Canonical actor roster mismatch")
# Recheck authoritative boxes before touching visual-only components.
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1])
    c,s=a.get_actor_bounds(True)
    expected=data["boxes"][i]
    if not a.get_actor_enable_collision() or any(abs(v-e*100)>1 for v,e in zip((c.x,c.y,c.z),expected["center"])) or any(abs(2*v-e*100)>1 for v,e in zip((s.x,s.y,s.z),expected["size"])):
        raise RuntimeError("Canonical collision changed")
base=unreal.load_asset("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy")
families={k:unreal.load_asset("/Game/Generated/Materials/M_Art2_"+k) for k in ("Limestone","Timber","Textile")}
if not all(families.values()):raise RuntimeError("Generate art revision 2 materials first")
cube=unreal.load_asset("/Engine/BasicShapes/Cube.Cube")
if not base or not cube:raise RuntimeError("Generate materials first")
tools=unreal.AssetToolsHelpers.get_asset_tools()
materials={}
for name,color in planner["TONES"].items():
    path="/Game/Generated/Materials/MI_Dress_"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset("MI_Dress_"+name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not m:raise RuntimeError("Missing dressing material")
    family="Timber" if name=="Timber" else "Textile" if name in ("Ochre","Sage","Terracotta") else "Limestone"
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,base if name=="Iron" else families[family])
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",2.)
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*color,1))
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",.72 if name=="Iron" else .86)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Material save failed")
    materials[name]=m
# Apply textured stone/timber to original boxes without changing their shape or collision.
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1]);size=data["boxes"][i]["size"]
    tone="Paving" if i==0 else "Sandstone" if i<5 else "Timber" if size[2]<=.21 else "Limestone"
    a.get_editor_property("static_mesh_component").set_material(0,materials[tone])
old=[a for a in existing if a.get_actor_label().startswith("Maskyr_Dress_")]
# Only replace our generated overlay, never user-authored geometry.
for a in old:
    if a.get_actor_enable_collision():raise RuntimeError("Unexpected colliding dressing actor")
    if not actors.destroy_actor(a):raise RuntimeError("Unable to replace generated dressing")
for p in parts:
    a=actors.spawn_actor_from_class(unreal.StaticMeshActor,unreal.Vector(*(n*100 for n in p["center"])))
    if not a:raise RuntimeError("Decoration spawn failed")
    a.set_actor_label(p["name"])
    a.set_actor_enable_collision(False)
    component=a.get_editor_property("static_mesh_component")
    component.set_static_mesh(cube)
    component.set_collision_profile_name("NoCollision")
    component.set_collision_enabled(unreal.CollisionEnabled.NO_COLLISION)
    component.set_editor_property("can_ever_affect_navigation",False)
    component.set_material(0,materials[p["tone"]])
    a.set_actor_scale3d(unreal.Vector(*p["size"]))
    if a.get_actor_enable_collision() or component.get_collision_enabled()!=unreal.CollisionEnabled.NO_COLLISION:
        raise RuntimeError("Visual overlay unexpectedly collides")
if not level.save_current_level():raise RuntimeError("Dressing save failed")
report.write_text(json.dumps({"version":planner["VERSION"],"layoutSha256":digest,"sourceSha256":hashlib.sha256(source.read_bytes()).hexdigest(),
    "decorations":len(parts),"canonicalBoxes":33,"collisionFree":True}),encoding="utf-8")
unreal.log("MASKYR_DISTRICT_DRESSING_GENERATED")
