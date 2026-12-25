"""Dress the generated Piazza del Pavone map from the pure plan in scripts/pavone-dressing.py. No gameplay collision."""
import hashlib
import json
import math
import os
from pathlib import Path
import runpy
import tempfile
import unreal

root=Path(__file__).resolve().parents[3]
sources=[root/"scripts"/name for name in ("pavone-dressing.py","pavone-furniture.py","pavone-homes.py","pavone-shapes.py","pavone-models.py")]
planner=runpy.run_path(str(sources[0]))
models=runpy.run_path(str(root/"scripts/pavone-models.py"))
model_source=Path(__file__).with_name("pavone_model_import.py")
model_import=runpy.run_path(str(model_source))
surface=runpy.run_path(str(root/"scripts/district-surfaces.py"))
plaster=runpy.run_path(str(root/"scripts/facade-surfaces.py"))
interior_surfaces=runpy.run_path(str(root/"scripts/interior-surfaces.py"))
water=runpy.run_path(str(root/"scripts/fountain-water.py"))
graph=runpy.run_path(str(Path(__file__).with_name("surface_material_graph.py")))
water_graph=runpy.run_path(str(Path(__file__).with_name("fountain_water_material.py")))
lantern_graph=runpy.run_path(str(Path(__file__).with_name("lantern_material.py")))
photos=runpy.run_path(str(root/"scripts/pavone-surfaces.py"))
photo_source=Path(__file__).with_name("world_surface_material.py")
photo_graph=runpy.run_path(str(photo_source))

raw=Path(os.environ["MASKYR_VERTICAL_LAYOUT"]).read_bytes()
data=json.loads(raw)
prepared=os.environ.get("MASKYR_PIAZZA_MODEL_DIR")
ready={} if not prepared or os.environ.get("MASKYR_PIAZZA_MODELS")=="baseline" else models["prepared"](prepared)
model_lock=models["load"]() if ready else {}
plan=planner["plan"](data,{name:model_lock[name]["size_m"] for name in ready})
digest=hashlib.sha256(raw).hexdigest()
report=Path(os.environ["MASKYR_DRESS_REPORT"])
geometry=json.loads(Path(os.environ["MASKYR_VERTICAL_REPORT"]).read_text(encoding="utf-8-sig"))
box_count,link_count=len(data["boxes"]),len(data["links"])
if geometry.get("layoutSha256")!=digest or geometry.get("boxes")!=box_count or geometry.get("links")!=link_count:
    raise RuntimeError("Canonical geometry evidence mismatch")
level=unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors=unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
tools=unreal.AssetToolsHelpers.get_asset_tools()
if not level.load_level("/Game/Maskyr/Maps/HollowDistrictStudy"):
    raise RuntimeError("Generated map unavailable")
existing=actors.get_all_level_actors()
canonical=[a for a in existing if a.get_actor_label().startswith("Maskyr_Vertical_Box_")]
if len(canonical)!=box_count:raise RuntimeError("Canonical actor roster mismatch")
# Recheck authoritative boxes before touching visual-only components.
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1])
    c,s=a.get_actor_bounds(True)
    expected=data["boxes"][i]
    if not a.get_actor_enable_collision() or any(abs(v-e*100)>1 for v,e in zip((c.x,c.y,c.z),expected["center"])) or any(abs(2*v-e*100)>1 for v,e in zip((s.x,s.y,s.z),expected["size"])):
        raise RuntimeError("Canonical collision changed")

base=unreal.load_asset("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy")
if not base:raise RuntimeError("Generate materials first")
manifest=os.environ.get("MASKYR_DISTRICT_CC0_MANIFEST")
with tempfile.TemporaryDirectory() as work:
    inputs,surface_evidence=surface["prepare"](Path(work),manifest or None)
    prefix="District3_"+surface_evidence["packId"]+"_"
    folder="/Game/Generated/DistrictSurfaces"
    pbr=graph["ensure_surface_materials"]({"T_"+prefix+key:file for key,file in inputs.items()},surface["KINDS"],prefix,folder)
    pbr.update(graph["ensure_surface_materials"](
        {"T_Facade1_"+key:file for key,file in plaster["prepare"](Path(work)).items()},("Plaster",),"Facade1_",folder))
    # Herringbone bricks follow world position, so slabs of any size line up.
    cotto=graph["ensure_surface_materials"](
        {"T_Interior1_"+key:file for key,file in interior_surfaces["prepare"](Path(work)).items()},("Cotto",),"Interior1_",
        folder,period=interior_surfaces["PERIOD_CM"])["Cotto"]
    water_material=water_graph["ensure"](water["prepare"](Path(work)))
    maps={} if os.environ.get("MASKYR_PIAZZA_SURFACES")=="baseline" else photos["available"]()
    photographic={}
    if maps:
        lock=photos["load"]()
        identity=hashlib.sha256(photos["LOCK"].read_bytes()+photo_source.read_bytes()).hexdigest()[:8]
        photographic=photo_graph["ensure"](maps,{family:lock[family]["mean_linear"] for family in maps},
            photos["FAMILIES"],photos["CHROMA"],"Photo"+identity+"_",folder)
surfaces="photographic" if photographic else "baseline"
unreal.log("MASKYR_PIAZZA_SURFACES "+surfaces)
parents={"Wood":base,"Flat":base,"Metal":base,"Mirror":base,"Masonry":pbr["Masonry"],"Plaster":pbr["Plaster"],"Paving":pbr["Paving"],
         "Roofing":pbr["Roofing"],"Cotto":cotto,"Water":water_material,"Lantern":lantern_graph["ensure"](),
         "Daylight":lantern_graph["ensure"]("M_WindowDaylight1",(.95,.82,.60),1.4),
         "Flame":lantern_graph["ensure"]("M_Flame1",(1.,.46,.11),7.)}
parents.update(photographic)
for parent in set(parents.values()):
    parent.set_editor_property("used_with_instanced_static_meshes",True)
    unreal.MaterialEditingLibrary.recompile_material(parent)
    if not assets.save_loaded_asset(parent,only_if_is_dirty=False):raise RuntimeError("Material usage save failed")

material_folder="/Game/Generated/Piazza"
instances={}
TILES=(1,2,3,4,6,8,12,16,24,32,48,64,80)
def material(tone,size=1.):
    family,color,roughness,metallic=plan["tones"][tone]
    tile=min(TILES,key=lambda t:abs(t-size/2)) if family in ("Masonry","Plaster","Paving","Roofing") else 1
    key=(tone,tile)
    if key in instances:return instances[key]
    name="MI_Pavone_%s_%d"%(tone,tile)
    path=material_folder+"/"+name
    m=unreal.load_asset(path) if assets.does_asset_exist(path) else tools.create_asset(
        name,material_folder,unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not isinstance(m,unreal.MaterialInstanceConstant):raise RuntimeError("Missing material instance "+name)
    edit=unreal.MaterialEditingLibrary
    edit.set_material_instance_parent(m,parents[family])
    edit.set_material_instance_scalar_parameter_value(m,"Tile",float(tile))
    edit.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(color[0],color[1],color[2],1))
    edit.set_material_instance_scalar_parameter_value(m,"Roughness",roughness)
    if family in ("Flat","Wood","Metal","Mirror"):
        edit.set_material_instance_scalar_parameter_value(m,"Metallic",metallic)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Material save failed")
    instances[key]=m
    return m

hidden=0
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1])
    tone=plan["boxes"][i]
    a.set_actor_hidden_in_game(tone is None)
    if tone is None:hidden+=1
    else:a.get_editor_property("static_mesh_component").set_material(0,material(tone,max(data["boxes"][i]["size"])))

for a in existing:
    if a.get_actor_label().startswith(("Maskyr_Pavone_","Maskyr_PavoneLight_")):
        if a.get_actor_enable_collision():raise RuntimeError("Unexpected colliding dressing actor")
        if not actors.destroy_actor(a):raise RuntimeError("Unable to replace generated dressing")

meshes={name:unreal.load_asset("/Engine/BasicShapes/%s.%s"%(name,name)) for name in ("Cube","Cylinder","Sphere","Cone")}
if not all(meshes.values()):raise RuntimeError("Engine basic shapes unavailable")
groups={}
for p in plan["parts"]:groups.setdefault((p["shape"],p["tone"],p["shadow"],p["cull"]),[]).append(p)
placed=0
for number,((shape,tone,shadow,cull),members) in enumerate(sorted(groups.items())):
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Dressing batch spawn failed: "+tone)
    batch.set_actor_label("Maskyr_Pavone_%03d_%s"%(number,tone))
    batch.set_actor_enable_collision(False)
    transforms=[unreal.Transform(location=unreal.Vector(*(v*100 for v in p["center"])),
        # Planner rotations are (pitch, yaw, roll); the Python constructor is (roll, pitch, yaw).
        rotation=unreal.Rotator(roll=p["rotation"][2],pitch=p["rotation"][0],yaw=p["rotation"][1]),
        scale=unreal.Vector(*p["size"])) for p in members]
    batch.configure(meshes[shape],material(tone,max(members[0]["size"])),transforms,shadow)
    component=batch.get_component_by_class(unreal.HierarchicalInstancedStaticMeshComponent)
    if not component or component.get_instance_count()!=len(members) or batch.get_actor_enable_collision():
        raise RuntimeError("Dressing batch incomplete or colliding: "+tone)
    if cull:component.set_cull_distances(cull-500,cull)
    placed+=len(members)

props={}
if plan["models"]:
    identity=hashlib.sha256(models["LOCK"].read_bytes()+model_source.read_bytes()).hexdigest()[:8]
    props=model_import["ensure"](ready,model_lock,"Prop"+identity+"_",material_folder+"/Models")
unreal.log("MASKYR_PIAZZA_MODELS %d"%len(plan["models"]))
model_groups={}
for p in plan["models"]:model_groups.setdefault((p["model"],p["cull"]),[]).append(p)
for number,((name,cull),members) in enumerate(sorted(model_groups.items())):
    mesh,surface_material,size,middle=props[name]
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Model batch spawn failed: "+name)
    batch.set_actor_label("Maskyr_Pavone_Model_%03d_%s"%(number,name))
    batch.set_actor_enable_collision(False)
    transforms=[]
    for p in members:
        scale=[p["size"][i]*100/size[i] for i in range(3)]
        yaw=math.radians(p["rotation"][1])
        x,y,z=(middle[i]*scale[i] for i in range(3))
        transforms.append(unreal.Transform(
            location=unreal.Vector(p["center"][0]*100-x*math.cos(yaw)+y*math.sin(yaw),
                p["center"][1]*100-x*math.sin(yaw)-y*math.cos(yaw),p["center"][2]*100-z),
            rotation=unreal.Rotator(roll=0,pitch=0,yaw=p["rotation"][1]),scale=unreal.Vector(*scale)))
    batch.configure(mesh,surface_material,transforms,True)
    component=batch.get_component_by_class(unreal.HierarchicalInstancedStaticMeshComponent)
    if not component or component.get_instance_count()!=len(members) or batch.get_actor_enable_collision():
        raise RuntimeError("Model batch incomplete or colliding: "+name)
    if cull:component.set_cull_distances(cull-500,cull)

for number,p in enumerate(plan["lights"]):
    light=actors.spawn_actor_from_class(unreal.PointLight,unreal.Vector(*(v*100 for v in p["position"])),unreal.Rotator())
    if not light:raise RuntimeError("Light spawn failed: "+p["feature"])
    light.set_actor_label("Maskyr_PavoneLight_%03d"%number)
    light.set_actor_enable_collision(False)
    component=light.get_component_by_class(unreal.PointLightComponent)
    component.set_mobility(unreal.ComponentMobility.MOVABLE)
    component.set_editor_property("use_temperature",False)
    component.set_editor_property("intensity_units",unreal.LightUnits.LUMENS)
    component.set_editor_property("intensity",p["lumens"])
    component.set_editor_property("attenuation_radius",p["radius"])
    component.set_editor_property("use_inverse_squared_falloff",True)
    r,g,b=p["color"]
    # Unreal's Python Color takes blue first, so the channels are named.
    component.set_editor_property("light_color",unreal.Color(r=r,g=g,b=b,a=255))
    actual=component.get_editor_property("light_color")
    if (actual.r,actual.g,actual.b)!=(r,g,b):raise RuntimeError("Light color mismatch")
    component.set_editor_property("cast_shadows",False)
    component.set_editor_property("max_draw_distance",4500.)
    component.set_editor_property("max_distance_fade_range",800.)

if not level.save_current_level():raise RuntimeError("Dressing save failed")
report.write_text(json.dumps({"version":plan["version"],"map":data["map"],"layoutSha256":digest,
    "sourceSha256":{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sources},
    "canonicalBoxes":box_count,"canonicalLinks":link_count,"hiddenBoxes":hidden,"parts":placed,"batches":len(groups),
    "lights":len(plan["lights"]),"models":len(plan["models"]),"surfaces":surfaces,"collisionFree":True,"nativeReview":"pending"}),encoding="utf-8")
unreal.log("MASKYR_PIAZZA_DRESSED parts=%d models=%d lights=%d"%(placed,len(plan["models"]),len(plan["lights"])))
