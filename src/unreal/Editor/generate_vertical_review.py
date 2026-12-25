"""Create collision-enabled vertical geometry from the C# district, never overwrite a map."""
import hashlib
import json
import math
import os
from pathlib import Path
import unreal

raw=Path(os.environ["MASKYR_VERTICAL_LAYOUT"]).read_bytes()
data=json.loads(raw)
# The Piazza del Pavone has whole buildings of walls and furniture, so its bound is higher.
limit=8192 if data.get("version")==4 else 2048
if (data.get("version"),data.get("map")) not in ((2,"hollow-district-v2-study"),(3,"hollow-district-v3"),(4,"piazza-del-pavone-v1")) or not 1<=len(data.get("boxes",[]))<=limit or not 1<=len(data.get("links",[]))<=limit:
    raise RuntimeError("Unexpected vertical district contract")
if data["version"]==2 and (len(data["boxes"])!=33 or len(data["links"])!=16):
    raise RuntimeError("Unexpected study district contract")
def vector(values,positive=False):
    if not isinstance(values,list) or len(values)!=3 or not all(type(v) in (float,int) and math.isfinite(v) and abs(v)<=200 for v in values):
        raise RuntimeError("Invalid spatial vector")
    if positive and min(values)<=0:raise RuntimeError("Invalid box dimensions")
    return [v*100 for v in values]
boxes=[(vector(b["center"]),vector(b["size"],True)) for b in data["boxes"]]
path="/Game/Maskyr/Maps/HollowDistrictStudy"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
level=unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors=unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
if assets.does_asset_exist(path):raise RuntimeError("Preserve existing district map")
cube=unreal.load_asset("/Engine/BasicShapes/Cube.Cube")
if not isinstance(cube,unreal.StaticMesh) or not level.new_level(path):raise RuntimeError("Cannot create district")
# Optional generated PBR study materials. The geometry is unchanged.
base=unreal.load_asset("/Game/Generated/Materials/M_MaskyrStudyDetailV3.M_MaskyrStudyDetailV3")
if not base:base=unreal.load_asset("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy")
tones={}
if base:
    factory=unreal.MaterialInstanceConstantFactoryNew()
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    for name,color in (("Ground",(.24,.22,.19)),("Plaster",(.61,.45,.31)),("Deck",(.25,.16,.10)),("Boundary",(.26,.26,.23))):
        package="/Game/Generated/Materials/MI_District_"+name
        mat=unreal.load_asset(package) if assets.does_asset_exist(package) else tools.create_asset(
            "MI_District_"+name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,factory)
        if not mat:raise RuntimeError("Cannot create district material")
        unreal.MaterialEditingLibrary.set_material_instance_parent(mat,base)
        unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(mat,"Color",unreal.LinearColor(*color,1))
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(mat,"Roughness",.88)
        if not assets.save_loaded_asset(mat,only_if_is_dirty=False):raise RuntimeError("Cannot save district material")
        tones[name]=mat
for i,(center,size) in enumerate(boxes):
    actor=actors.spawn_actor_from_class(unreal.StaticMeshActor,unreal.Vector(*center))
    if not actor:raise RuntimeError("Cannot spawn district geometry")
    actor.set_actor_label("Maskyr_Vertical_Box_%02d"%i)
    component=actor.get_editor_property("static_mesh_component")
    component.set_static_mesh(cube)
    component.set_mobility(unreal.ComponentMobility.STATIC)
    component.set_collision_profile_name("BlockAll")
    component.set_collision_enabled(unreal.CollisionEnabled.QUERY_AND_PHYSICS)
    actor.set_actor_scale3d(unreal.Vector(*(v/100 for v in size)))
    if tones:
        tone="Ground" if i==0 else "Boundary" if i<5 else "Deck" if size[2]<=21 else "Plaster"
        component.set_material(0,tones[tone])
    origin,extent=actor.get_actor_bounds(True)
    if not actor.get_actor_enable_collision() or any(abs(v-e)>1 for v,e in zip((origin.x,origin.y,origin.z),center)) or any(abs(v*2-e)>1 for v,e in zip((extent.x,extent.y,extent.z),size)):
        raise RuntimeError("District collision geometry mismatch")
for link in data["links"]:
    for name in ("entry","exit"):
        marker=actors.spawn_actor_from_class(unreal.TargetPoint,unreal.Vector(*vector(link[name])))
        if not marker:raise RuntimeError("Missing traversal marker")
        marker.set_actor_label("Traversal_%d_%s"%(link["id"],name))
if not level.save_current_level():raise RuntimeError("District save failed")
Path(os.environ["MASKYR_VERTICAL_REPORT"]).write_text(json.dumps({"layoutSha256":hashlib.sha256(raw).hexdigest(),
    "boxes":len(boxes),"links":len(data["links"]),"map":path,"navigationBuilt":False,"materialStudy":bool(tones)}),encoding="utf-8")
unreal.log("MASKYR_VERTICAL_GEOMETRY_GENERATED")
