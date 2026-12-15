"""Generate collision-enabled courtyard map from the actual C# layout export.

No approved authored map is overwritten. Recast build and audit remain separate.
"""
import hashlib
import json
import os
from pathlib import Path
import runpy
import unreal

layout=Path(os.environ["MASKYR_LAYOUT_EXPORT"])
plan=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/unreal-layout.py"))["plan"]
raw=layout.read_bytes()
data=plan(json.loads(raw.decode("utf-8-sig")))
path="/Game/Maskyr/Maps/HollowCourtyard"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
level=unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors=unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
if assets.does_asset_exist(path):
    raise RuntimeError("Map already exists; preserve authored work")
cube=unreal.load_asset("/Engine/BasicShapes/Cube.Cube")
if not isinstance(cube,unreal.StaticMesh):
    raise RuntimeError("Engine collision cube unavailable")
if not level.new_level(path):
    raise RuntimeError("Cannot create navigation map")
def box(name,part):
    actor=actors.spawn_actor_from_class(unreal.StaticMeshActor,unreal.Vector(*part["center"]))
    if not actor:
        raise RuntimeError("Cannot create "+name)
    actor.set_actor_label(name)
    component=actor.get_editor_property("static_mesh_component")
    component.set_static_mesh(cube)
    component.set_mobility(unreal.ComponentMobility.STATIC)
    component.set_collision_profile_name("BlockAll")
    component.set_collision_enabled(unreal.CollisionEnabled.QUERY_AND_PHYSICS)
    component.set_editor_property("can_ever_affect_navigation",True)
    actor.set_actor_scale3d(unreal.Vector(*(v/100 for v in part["size"])))
    if not actor.get_actor_enable_collision():
        raise RuntimeError("Collision disabled")
    origin,extent=actor.get_actor_bounds(True)
    if any(abs(actual-expected)>1 for actual,expected in zip((origin.x,origin.y,origin.z),part["center"])) or any(abs(actual*2-expected)>1 for actual,expected in zip((extent.x,extent.y,extent.z),part["size"])):
        raise RuntimeError("Generated collision bounds differ from canonical geometry")
    return actor
box("Maskyr_Nav_Floor",data["floor"])
for i,part in enumerate(data["boxes"]):
    box("Maskyr_Nav_Obstacle_%02d"%i,part)
for i,p in enumerate(data["spawns"]):
    actor=actors.spawn_actor_from_class(unreal.PlayerStart,unreal.Vector(*p))
    if not actor:raise RuntimeError("Missing spawn")
    actor.set_actor_label("Maskyr_Nav_Spawn_%d"%(i+1))
bounds=actors.spawn_actor_from_class(unreal.NavMeshBoundsVolume,unreal.Vector(0,0,120))
if not bounds:
    raise RuntimeError("Cannot create NavMesh bounds volume")
bounds.set_actor_label("Maskyr_Navigation_Bounds")
# Scale the actual volume brush bounds, not an assumed default cube size.
_,extent=bounds.get_actor_bounds(False)
if min(extent.x,extent.y,extent.z)<=0:
    # Preserve the generated geometry for editor authoring, but do not claim readiness.
    level.save_current_level()
    raise RuntimeError("Empty navigation brush; author bounds in editor, then Build Paths")
scale=bounds.get_actor_scale3d()
bounds.set_actor_scale3d(unreal.Vector(scale.x*1220/extent.x,scale.y*1020/extent.y,scale.z*300/extent.z))
_,actual=bounds.get_actor_bounds(False)
if actual.x<1210 or actual.y<1010 or actual.z<290:
    raise RuntimeError("Navigation bounds too small")
if not level.save_current_level():
    raise RuntimeError("Cannot save generated navigation map")
Path(os.environ["MASKYR_LAYOUT_REPORT"]).write_text(json.dumps({"layoutSha256":hashlib.sha256(raw).hexdigest(),"obstacles":len(data["boxes"]),"spawns":len(data["spawns"]),"map":path,"navigationBuilt":False}),encoding="utf-8")
unreal.log("MASKYR_NAV_GEOMETRY_GENERATED; Build Paths and run authored NavMesh audit before acceptance")
