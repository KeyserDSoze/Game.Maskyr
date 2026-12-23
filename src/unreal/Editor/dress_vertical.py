"""Dress the generated v3 piazza map: PBR masses, procedural facades, optional CC0 details, roof terraces and piazza props. No gameplay collision."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import tempfile
import unreal

root=Path(__file__).resolve().parents[3]
source=root/"scripts/piazza-dressing.py"
planner=runpy.run_path(str(source))
batch_source=root/"scripts/district-batches.py"
batch_planner=runpy.run_path(str(batch_source))
tones=dict(runpy.run_path(str(root/"scripts/district-dressing.py"))["TONES"])
tones.update({"WindowRecess":(.035,.029,.023),"WindowGlass":(.045,.034,.024),"ShutterGreen":(.12,.22,.13),"ShutterBrown":(.15,.075,.035)})
tones.update({"WindowDaylight":(.62,.55,.42)})
tones.update({"FloorOak":(.38,.24,.14),"FloorOakLight":(.44,.29,.17),"FloorOakDark":(.32,.19,.10)})
floorboard_source=root/"scripts/district-floorboards.py"
floorboards=runpy.run_path(str(floorboard_source))
street_source=root/"scripts/district-street-paving.py"
street_paving=runpy.run_path(str(street_source))
storey_source=root/"scripts/district-storeys.py"
storeys=runpy.run_path(str(storey_source))
interior_stair_source=root/"scripts/district-interior-stairs.py"
interior_stairs=runpy.run_path(str(interior_stair_source))
shop_source=root/"scripts/district-shop-interiors.py"
shops=runpy.run_path(str(shop_source))
furniture_source=root/"scripts/district-storey-furniture.py"
stair_path_source=root/"scripts/district-stair-paths.py"
storey_furniture=runpy.run_path(str(furniture_source))
ornament_source=root/"scripts/district-room-ornaments.py"
ornaments=runpy.run_path(str(ornament_source))
enclosure_source=root/"scripts/district-stair-enclosures.py"
enclosures=runpy.run_path(str(enclosure_source))
rail_source=root/"scripts/district-stair-rails.py"
rails=runpy.run_path(str(rail_source))
upper_source=root/"scripts/district-upper-interiors.py"
upper=runpy.run_path(str(upper_source))
ground_source=root/"scripts/district-ground-interiors.py"
ground=runpy.run_path(str(ground_source))
gallery_source=root/"scripts/district-gallery-arches.py"
gallery=runpy.run_path(str(gallery_source))
classical_source=root/"scripts/district-renaissance-detail.py"
classical=runpy.run_path(str(classical_source))
residential_source=root/"scripts/district-residential-details.py"
residential=runpy.run_path(str(residential_source))
palace_source=root/"scripts/district-palaces.py"
palaces=runpy.run_path(str(palace_source))
facade_source=root/"scripts/district-facades.py"
facades=runpy.run_path(str(facade_source))
palazzo_source=root/"scripts/district-palazzo.py"
palazzo=runpy.run_path(str(palazzo_source))
lighting_source=root/"scripts/district-lighting.py"
lighting=runpy.run_path(str(lighting_source))
plaster_source=root/"scripts/facade-surfaces.py"
plaster=runpy.run_path(str(plaster_source))
water_source=root/"scripts/fountain-water.py"
water=runpy.run_path(str(water_source))
water_graph=runpy.run_path(str(Path(__file__).with_name("fountain_water_material.py")))
lantern_graph=runpy.run_path(str(Path(__file__).with_name("lantern_material.py")))
kit_planner=runpy.run_path(str(root/"scripts/renaissance-map.py"))
raw=Path(os.environ["MASKYR_VERTICAL_LAYOUT"]).read_bytes()
data=json.loads(raw)
if data.get("version")!=3 or data.get("map")!="hollow-district-v3":raise RuntimeError("District v3 layout required")
boundary_source=root/"scripts/district-boundaries.py"
boundary=runpy.run_path(str(boundary_source))
boundary_parts=boundary["plan"](data)
parts=batch_planner["district_parts"](data)
planter_relief_parts=planner["planter_reliefs"]()
facade_plan=facades["plan"](data)
palace_parts=palaces["plan"](data)
floor_parts=floorboards["plan"](data)
street_parts=street_paving["plan"](data)
storey_parts=storeys["plan"](data)
interior_stair_parts=interior_stairs["plan"](data)
furniture_parts=storey_furniture["plan"](data)
shop_parts=shops["plan"](data)
rail_parts=rails["plan"](data)
ornament_parts=ornaments["plan"](data)
enclosure_parts=enclosures["plan"](data)
upper_parts=upper["plan"](data)+upper["fixtures"](data)
ground_parts=ground["plan"](data)
upper_lamps=upper["lanterns"](data)
gallery_parts=gallery["plan"](data)
classical_parts=classical["plan"](data)
residential_parts=residential["plan"](data)
palazzo_parts=palazzo["plan"](data)
report=Path(os.environ["MASKYR_DRESS_REPORT"])
geometry=json.loads(Path(os.environ["MASKYR_VERTICAL_REPORT"]).read_text(encoding="utf-8-sig"))
digest=hashlib.sha256(raw).hexdigest()
box_count,link_count=len(data["boxes"]),len(data["links"])
if geometry.get("layoutSha256")!=digest or geometry.get("boxes")!=box_count or geometry.get("links")!=link_count:
    raise RuntimeError("Canonical geometry evidence mismatch")
level=unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors=unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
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
families={k:unreal.load_asset("/Game/Generated/Materials/M_Art2_"+k) for k in ("Limestone","Timber","Textile")}
if not base or not all(families.values()):raise RuntimeError("Generate art revision 2 materials first")
surface_source=root/"scripts/district-surfaces.py"
surface=runpy.run_path(str(surface_source))
graph=runpy.run_path(str(Path(__file__).with_name("surface_material_graph.py")))
manifest=os.environ.get("MASKYR_DISTRICT_CC0_MANIFEST")
with tempfile.TemporaryDirectory() as work:
    inputs,surface_evidence=surface["prepare"](Path(work),manifest or None)
    prefix="District3_"+surface_evidence["packId"]+"_"
    district_folder="/Game/Generated/DistrictSurfaces"
    district_materials=graph["ensure_surface_materials"](
        {"T_"+prefix+key:file for key,file in inputs.items()},surface["KINDS"],prefix,district_folder)
    plaster_inputs=plaster["prepare"](Path(work))
    district_materials.update(graph["ensure_surface_materials"](
        {"T_Facade1_"+key:file for key,file in plaster_inputs.items()},("Plaster",),"Facade1_",district_folder))
    water_material=water_graph["ensure"](water["prepare"](Path(work)))
    lantern_material=lantern_graph["ensure"]()
    # Daylight seen through leaded glass: far paler than a flame.
    daylight_material=lantern_graph["ensure"]("M_WindowDaylight1",(.95,.82,.60),1.4)
district_materials["Timber"]=families["Timber"]
meshes={
    "Cube":unreal.load_asset("/Engine/BasicShapes/Cube.Cube"),
    "Cylinder":unreal.load_asset("/Engine/BasicShapes/Cylinder.Cylinder"),
    "Sphere":unreal.load_asset("/Engine/BasicShapes/Sphere.Sphere"),
    "Cone":unreal.load_asset("/Engine/BasicShapes/Cone.Cone")
}
if not all(meshes.values()):raise RuntimeError("Load the district primitive set first")
mesh_import=runpy.run_path(str(Path(__file__).with_name("import_district_meshes.py")))
district_meshes,mesh_evidence=mesh_import["ensure"](Path(os.environ["MASKYR_DISTRICT_MESHES"]),root)
meshes.update(district_meshes)
kit_source=os.environ.get("MASKYR_RENAISSANCE_KIT")
kit_evidence=None
kit_meshes={}
kit_parts=[]
if kit_source:
    source_folder=Path(kit_source).resolve()
    evidence_path=root/"TestResults/Unreal/renaissance/import.json"
    if not evidence_path.is_file():raise RuntimeError("Renaissance kit import evidence missing")
    kit_evidence=json.loads(evidence_path.read_text(encoding="utf-8-sig"))
    if kit_evidence.get("version")!=3 or kit_evidence.get("artRevision")!=8 or kit_evidence.get("plannerVersion")!=kit_planner["VERSION"]:
        raise RuntimeError("Renaissance kit evidence version mismatch")
    if Path(kit_evidence.get("sourceDirectory","")).resolve()!=source_folder:
        raise RuntimeError("Renaissance kit evidence points to another source")
    expected={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in
        [source_folder/name for name in kit_planner["asset_files"]()]}
    if kit_evidence.get("sourceSha256")!=expected or set(kit_evidence.get("assets",{}))!=set(expected):
        raise RuntimeError("Renaissance kit source evidence is stale")
    for name,texture_digest in kit_evidence.get("textureSha256",{}).items():
        texture=source_folder.parent/"Textures"/name
        if not texture.is_file() or hashlib.sha256(texture.read_bytes()).hexdigest()!=texture_digest:
            raise RuntimeError("Renaissance texture evidence is stale: "+name)
    if len(kit_evidence.get("textureSha256",{}))<15 or len(kit_evidence.get("materials",[]))!=10:
        raise RuntimeError("Renaissance native material evidence incomplete")
    for name,asset_path in kit_evidence["assets"].items():
        mesh=unreal.load_asset(asset_path)
        if not isinstance(mesh,unreal.StaticMesh):raise RuntimeError("Imported Renaissance mesh missing: "+name)
        kit_meshes[name]=mesh
    kit_parts=kit_planner["plan"](data)
caps=kit_planner["roof_caps"](data)
tools=unreal.AssetToolsHelpers.get_asset_tools()
materials={}
pbr_tones={"Limestone","Sandstone","Mortar","Paving","RoofTile","Timber","PiazzaWarm","PiazzaPale","PiazzaShade"}
# The procedural timber family stretched a blue zigzag over every scaled box; planks read better as warm brown on the masonry PBR set.
WOOD_COLOR=(.34,.205,.115)
CANONICAL_MASONRY=(.60,.49,.37)
CANONICAL_PAVING=(.57,.54,.47)
def tone_color(name):return WOOD_COLOR if name=="Timber" else tones[name]
for name,color in tones.items():
    color=tone_color(name)
    path="/Game/Generated/Materials/MI_Dress_"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset("MI_Dress_"+name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not m:raise RuntimeError("Missing dressing material")
    family="Timber" if name=="Timber" or name.startswith("FloorOak") else "Textile" if name in ("Ochre","Sage","Terracotta") else "Limestone"
    if name=="LanternGlass":
        parent=lantern_material
    elif name=="WindowDaylight":
        parent=daylight_material
    elif name=="Water":
        parent=water_material
    elif name.startswith("Plaster"):
        parent=district_materials["Plaster"]
    elif name in pbr_tones:
        parent=district_materials["Roofing" if name=="RoofTile" else "Paving" if name in ("Paving","PiazzaWarm","PiazzaPale","PiazzaShade") else "Masonry"]
    else:
        parent=base if name in ("Iron","Water","WindowRecess","WindowGlass","ShutterGreen","ShutterBrown") or name.startswith("Plaster") else families[family]
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,parent)
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",2.)
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*color,1))
    roughness=.38 if name=="LanternGlass" else .95 if name=="WindowGlass" else .38 if name=="Water" else .72 if name=="Iron" else .92 if name=="Timber" else .82 if name.startswith("Plaster") or name=="RoofTile" else .86
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",roughness)
    if name=="LanternGlass":
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"GlowStrength",.24)
    if name not in ("Iron","Water","LanternGlass","WindowDaylight"):
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Metallic",0.)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Material save failed")
    materials[name]=m
# Boxes share instances per surface family and tile density: one saved asset per box made the dressing step take a quarter of an hour.
TILE_BUCKETS=(1,2,3,4,6,8,12,16,24,32,48)
box_instances={}
visible_boxes=0
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1]);size=data["boxes"][i]["size"]
    family,wanted=("Paving",max(size[0],size[1])/2) if i==0 else ("Masonry",max(size)/2)
    tile=min(TILE_BUCKETS,key=lambda b:abs(b-wanted))
    key=(family,tile)
    if key not in box_instances:
        name="MI_District3_%s_%d"%(family,tile)
        path=district_folder+"/"+name
        m=unreal.load_asset(path)
        if not m:
            m=tools.create_asset(name,district_folder,unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
        if not isinstance(m,unreal.MaterialInstanceConstant):raise RuntimeError("Missing canonical surface instance")
        unreal.MaterialEditingLibrary.set_material_instance_parent(m,district_materials[family])
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",float(tile))
        tint=CANONICAL_MASONRY if family=="Masonry" else CANONICAL_PAVING
        unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*tint,1))
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",.95)
        if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Canonical surface save failed")
        box_instances[key]=m
    a.get_editor_property("static_mesh_component").set_material(0,box_instances[key])
    # Keep canonical walls and floors visible. Only hide props with a replacement.
    hidden=planner["hidden_canonical_box"](data["boxes"][i],data,bool(kit_evidence))
    a.set_actor_hidden_in_game(hidden)
    visible_boxes+=0 if hidden else 1
old=[a for a in existing if a.get_actor_label().startswith(
    ("Maskyr_Dress_","Maskyr_Market_","Maskyr_City_","Maskyr_DressBatch_","Maskyr_Renaissance_","Maskyr_FacadeBatch_"))]
# Only replace our generated overlay, never user-authored geometry.
for a in old:
    if a.get_actor_enable_collision():raise RuntimeError("Unexpected colliding dressing actor")
    if not actors.destroy_actor(a):raise RuntimeError("Unable to replace generated dressing")
def rotator(values):
    # Planner rotations are (pitch, yaw, roll); the Python constructor is (roll, pitch, yaw).
    return unreal.Rotator(roll=values[2],pitch=values[0],yaw=values[1])
# UE 5.9 no longer exposes MathLibrary.make_transform to Python; the Transform constructor works across versions.
def make_transform(location,rotation,scale):
    return unreal.Transform(location=location,rotation=rotation,scale=scale)
def spawn(name,mesh,location,scale,rotation,material=None,shadow=True):
    a=actors.spawn_actor_from_class(unreal.StaticMeshActor,unreal.Vector(*(n*100 for n in location)))
    if not a:raise RuntimeError("Decoration spawn failed: "+name)
    a.set_actor_label(name)
    a.set_actor_enable_collision(False)
    component=a.get_editor_property("static_mesh_component")
    component.set_static_mesh(mesh)
    component.set_collision_profile_name("NoCollision")
    component.set_collision_enabled(unreal.CollisionEnabled.NO_COLLISION)
    component.set_editor_property("can_ever_affect_navigation",False)
    if material:component.set_material(0,material)
    component.set_mobility(unreal.ComponentMobility.STATIC)
    component.set_editor_property("cast_shadow",shadow)
    a.set_actor_scale3d(unreal.Vector(*scale))
    a.set_actor_rotation(rotator(rotation),False)
    if a.get_actor_enable_collision() or component.get_collision_enabled()!=unreal.CollisionEnabled.NO_COLLISION:
        raise RuntimeError("Visual detail unexpectedly collides: "+name)
    return component
# Quaternius plaster is a warm marble; each building gets its own tint so the city does not read as one stain.
PALETTE_TINTS={"Cream":(1.15,1.15,1.15),"Ochre":(1.3,1.05,.6),"Rose":(1.25,.88,.82),"Sage":(.92,1.08,.9),"Stone":(1.0,1.05,1.12)}
ROOF_COLORS=((.42,.15,.09),(.5,.2,.1),(.3,.12,.08),(.58,.28,.16),(.38,.22,.16))
tinted_cache={}
def tinted_kit_material(base_name,palette):
    key=(base_name,palette)
    if key in tinted_cache:return tinted_cache[key]
    name="MI_KitTint_%s_%s"%(base_name,palette)
    path="/Game/Generated/RenaissanceKit/Materials/"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset(name,"/Game/Generated/RenaissanceKit/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    parent=unreal.load_asset("/Game/Generated/RenaissanceKit/Materials/M_Kit_"+base_name)
    if not m or not parent:raise RuntimeError("Missing kit tint material: "+name)
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,parent)
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Tint",unreal.LinearColor(*PALETTE_TINTS[palette],1))
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Kit tint save failed: "+name)
    tinted_cache[key]=m;return m
tile_bucket=batch_planner["tile_bucket"]
FLOOR_TINT={"Limestone":(.72,.67,.58),"Sandstone":(.62,.51,.38),"Mortar":(.40,.36,.30),"Paving":(.56,.51,.43),"PiazzaWarm":(.55,.44,.33),"PiazzaPale":(.61,.52,.41),"PiazzaShade":(.47,.39,.30)}
instances={}
def instance(tone,size,floor):
    tile=tile_bucket(size);key=(tone,floor,tile)
    if key in instances:return instances[key]
    name="MI_Dress_%s_%s_%d"%(tone,"F" if floor else "W",tile)
    path="/Game/Generated/Materials/"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset(name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not m:raise RuntimeError("Missing piazza material instance")
    parent=district_materials["Paving"] if floor and tone in FLOOR_TINT else materials[tone].get_editor_property("parent")
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,parent)
    color=FLOOR_TINT[tone] if floor and tone in FLOOR_TINT else tone_color(tone)
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",float(tile))
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*color,1))
    roughness=.95 if tone=="WindowGlass" else .38 if tone in ("Water","LanternGlass") else .9 if floor else .82
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",roughness)
    if tone=="LanternGlass":
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"GlowStrength",.24)
    if tone not in ("Iron","Water","LanternGlass","WindowDaylight"):
        unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Metallic",0.)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Piazza material save failed")
    instances[key]=m;return m
roof_instances={}
def roof_instance(tint,size):
    bucket=tile_bucket(size);key=(tint,bucket)
    if key in roof_instances:return roof_instances[key]
    name="MI_Dress_Roof_%d_%d"%(tint,bucket)
    m=unreal.load_asset("/Game/Generated/Materials/"+name)
    if not m:
        m=tools.create_asset(name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not m:raise RuntimeError("Missing roof material instance")
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,district_materials["Roofing"])
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",float(bucket))
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*ROOF_COLORS[tint],1))
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",.8)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Roof material save failed")
    roof_instances[key]=m;return m
# Warm point lights inside every room and house; the sun cannot reach under the upper storeys.
interior_lights=0
light_parts=parts+[{"feature":"loft-light","center":[p["center"][0],p["center"][1],p["center"][2]-.43],"size":[.24,.24,.25]}
                   for p in upper_lamps]+palazzo_parts
for p in light_parts:
    if p.get("feature") not in ("interior-light","loft-light"):continue
    preset=lighting["lantern"](p["feature"])
    light=actors.spawn_actor_from_class(unreal.PointLight,unreal.Vector(*(v*100 for v in lighting["source_position"](p))))
    if not light:raise RuntimeError("Interior light spawn failed")
    light.set_actor_label("Maskyr_City_Light_%02d"%interior_lights)
    light.set_actor_enable_collision(False)
    component=light.get_component_by_class(unreal.PointLightComponent)
    component.set_mobility(unreal.ComponentMobility.MOVABLE)
    if preset["units"]!="Lumens":raise RuntimeError("Unsupported lantern units")
    component.set_editor_property("use_temperature",False)
    component.set_editor_property("use_inverse_squared_falloff",True)
    component.set_editor_property("intensity_units",unreal.LightUnits.LUMENS)
    component.set_editor_property("intensity",preset["intensity"])
    component.set_editor_property("attenuation_radius",preset["radius"])
    component.set_editor_property("light_color",lighting["unreal_color"](unreal.Color,preset["color"]))
    actual=component.get_editor_property("light_color")
    if (actual.r,actual.g,actual.b)!=tuple(preset["color"]):raise RuntimeError("Lantern color mismatch")
    component.set_editor_property("cast_shadows",preset["shadows"])
    interior_lights+=1
# Daylight enters through every window, whether its shutter is open or closed.
window_lights=0
for p in lighting["window_lights"](data):
    preset=lighting["lantern"](p["feature"])
    light=actors.spawn_actor_from_class(unreal.RectLight,unreal.Vector(*(v*100 for v in p["position"])),
        unreal.Rotator(roll=0.,pitch=p["pitch"],yaw=p["yaw"]))
    if not light:raise RuntimeError("Window light spawn failed")
    light.set_actor_label("Maskyr_City_WindowLight_%02d"%window_lights)
    light.set_actor_enable_collision(False)
    component=light.get_component_by_class(unreal.RectLightComponent)
    component.set_mobility(unreal.ComponentMobility.MOVABLE)
    if preset["units"]!="Lumens":raise RuntimeError("Unsupported window light units")
    component.set_editor_property("use_temperature",False)
    component.set_editor_property("intensity_units",unreal.LightUnits.LUMENS)
    component.set_editor_property("intensity",preset["intensity"])
    component.set_editor_property("attenuation_radius",preset["radius"])
    component.set_editor_property("source_width",preset["width"]*100)
    component.set_editor_property("source_height",preset["height"]*100)
    component.set_editor_property("barn_door_angle",preset["barn"])
    component.set_editor_property("light_color",lighting["unreal_color"](unreal.Color,preset["color"]))
    component.set_editor_property("cast_shadows",preset["shadows"])
    window_lights+=1
# Street lanterns use a bounded shadowed fill, while wall glass is emissive only.
street_lights=0
for p in parts:
    if p.get("feature")!="street-light":continue
    preset=lighting["lantern"]("street-light")
    light=actors.spawn_actor_from_class(unreal.PointLight,unreal.Vector(*(v*100 for v in lighting["source_position"](p))))
    if not light:raise RuntimeError("Street light spawn failed")
    light.set_actor_label("Maskyr_City_StreetLight_%02d"%street_lights)
    light.set_actor_enable_collision(False)
    component=light.get_component_by_class(unreal.PointLightComponent)
    component.set_mobility(unreal.ComponentMobility.MOVABLE)
    if preset["units"]!="Lumens":raise RuntimeError("Unsupported lantern units")
    component.set_editor_property("use_temperature",False)
    component.set_editor_property("use_inverse_squared_falloff",True)
    component.set_editor_property("intensity_units",unreal.LightUnits.LUMENS)
    component.set_editor_property("intensity",preset["intensity"])
    component.set_editor_property("attenuation_radius",preset["radius"])
    component.set_editor_property("light_color",lighting["unreal_color"](unreal.Color,preset["color"]))
    actual=component.get_editor_property("light_color")
    if (actual.r,actual.g,actual.b)!=tuple(preset["color"]):raise RuntimeError("Lantern color mismatch")
    component.set_editor_property("cast_shadows",preset["shadows"])
    street_lights+=1
# One hierarchical instance component per material keeps the facade detail affordable.
facade_groups={}
for p in facade_plan["parts"]:
    facade_groups.setdefault((p["tone"],p["shape"]),[]).append(p)
for (tone,shape),group in sorted(facade_groups.items()):
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Facade batch spawn failed: "+tone)
    batch.set_actor_label("Maskyr_FacadeBatch_"+tone+"_"+shape)
    batch.set_actor_enable_collision(False)
    transforms=[make_transform(unreal.Vector(*(v*100 for v in p["center"])),
        rotator(p["rotation"]),unreal.Vector(*p["size"])) for p in group]
    batch.configure(meshes[shape],instance(tone,(12,12,12) if tone.startswith("Plaster") else (1,1,1),False),transforms,True)
    if batch.get_actor_enable_collision():raise RuntimeError("Facade batch unexpectedly collides")
# Interior boards share three timber batches and never affect collision or navigation.
floor_groups={}
for p in floor_parts:floor_groups.setdefault(p["tone"],[]).append(p)
for tone,group in sorted(floor_groups.items()):
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Floorboard batch failed")
    batch.set_actor_label("Maskyr_DressBatch_Floor_"+tone)
    batch.set_actor_enable_collision(False)
    transforms=[make_transform(unreal.Vector(*(v*100 for v in p["center"])),
        rotator(p["rotation"]),unreal.Vector(*p["size"])) for p in group]
    batch.configure(meshes["Cube"],instance(tone,(2,2,.006),True),transforms,False)
    if batch.get_actor_enable_collision():raise RuntimeError("Floorboard batch unexpectedly collides")
# Flush street flags and edging share a small number of unshadowed batches.
street_groups={}
for p in street_parts:street_groups.setdefault(p["tone"],[]).append(p)
for tone,group in sorted(street_groups.items()):
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Street paving batch failed")
    batch.set_actor_label("Maskyr_DressBatch_Street_"+tone)
    batch.set_actor_enable_collision(False)
    transforms=[make_transform(unreal.Vector(*(v*100 for v in p["center"])),
        rotator((0,0,0)),unreal.Vector(*p["size"])) for p in group]
    batch.configure(meshes["Cube"],instance(tone,(2,2,.008),True),transforms,False)
    if batch.get_actor_enable_collision():raise RuntimeError("Street paving unexpectedly collides")
# Batch city primitives with identical mesh, material density and shadow settings.
detail_groups=batch_planner["group"](storey_parts+interior_stair_parts+furniture_parts+shop_parts+rail_parts+ornament_parts+enclosure_parts+planter_relief_parts+classical_parts+upper_parts+ground_parts+gallery_parts+palace_parts+residential_parts+palazzo_parts)
for index,group in enumerate(detail_groups):
    shape,tone,tile,floor,shadow=group["key"]
    members=group["parts"]
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("Classical detail batch failed")
    batch.set_actor_label("Maskyr_DressBatch_Classical_%03d_%s"%(index,tone))
    batch.set_actor_enable_collision(False)
    transforms=[make_transform(unreal.Vector(*(v*100 for v in p["center"])),
        rotator(p["rotation"]),unreal.Vector(*p["size"])) for p in members]
    batch.configure(meshes[shape],instance(tone,members[0]["size"],floor),transforms,shadow)
    if batch.get_actor_enable_collision():raise RuntimeError("Classical detail unexpectedly collides")
primitive_groups=batch_planner["group"](parts)
for index,group in enumerate(primitive_groups):
    shape,tone,tile,floor,shadow=group["key"]
    members=group["parts"]
    batch=actors.spawn_actor_from_class(unreal.MaskyrFacadeBatch,unreal.Vector(0,0,0))
    if not batch:raise RuntimeError("District batch spawn failed")
    batch.set_actor_label("Maskyr_DressBatch_%03d_%s"%(index,tone))
    batch.set_actor_enable_collision(False)
    transforms=[make_transform(unreal.Vector(*(v*100 for v in p["center"])),
        rotator(p["rotation"]),unreal.Vector(*p["size"])) for p in members]
    batch.configure(meshes[shape],instance(tone,members[0]["size"],floor),transforms,shadow)
    if batch.get_actor_enable_collision():raise RuntimeError("District batch unexpectedly collides")
for cap in caps:
    material=instance(cap["tone"],cap["size"],True) if cap.get("tone") else roof_instance(cap["tint"],cap["size"])
    spawn(cap["name"],meshes["Cube"],cap["center"],cap["size"],(0,0,0),material,shadow=False)
for p in kit_parts:
    mesh=kit_meshes[kit_planner["ASSETS"][p["asset"]]]
    component=spawn(p["name"],mesh,p["location"],p["scale"],p["rotation"],shadow=p["category"]!="interior")
    if p.get("palette"):
        for slot,entry in enumerate(mesh.get_editor_property("static_materials")):
            current=entry.get_editor_property("material_interface")
            if current and current.get_name()=="M_Kit_Plaster":
                component.set_material(slot,tinted_kit_material("Plaster",p["palette"]))
if not level.save_current_level():raise RuntimeError("Dressing save failed")
total_parts=len(primitive_groups)+len(caps)+len(kit_parts)+len(facade_groups)+len(floor_groups)+len(street_groups)+len(detail_groups)
report.write_text(json.dumps({"version":planner["VERSION"],"layoutSha256":digest,"sourceSha256":hashlib.sha256(source.read_bytes()).hexdigest(),
    "decorations":total_parts,"primitiveDecorations":len(parts),"primitiveBatches":len(primitive_groups),
    "batchSourceSha256":hashlib.sha256(batch_source.read_bytes()).hexdigest(),"roofCaps":len(caps),"renaissanceDecorations":len(kit_parts),
    "canonicalBoxes":box_count,"canonicalLinks":link_count,"visibleCanonicalBoxes":visible_boxes,"collisionFree":True,"interiorLights":interior_lights,"streetLights":street_lights,"windowLights":window_lights,
    "streetPavingSourceSha256":hashlib.sha256(street_source.read_bytes()).hexdigest(),
    "streetPavingRevision":street_paving["VERSION"],"streetPavingInstances":len(street_parts),"streetPavingBatches":len(street_groups),
    "floorboardSourceSha256":hashlib.sha256(floorboard_source.read_bytes()).hexdigest(),
    "floorboardRevision":floorboards["VERSION"],"floorboardInstances":len(floor_parts),"floorboardBatches":len(floor_groups),
    "storeySourceSha256":hashlib.sha256(storey_source.read_bytes()).hexdigest(),"storeyInstances":len(storey_parts),
    "interiorStairSourceSha256":hashlib.sha256(interior_stair_source.read_bytes()).hexdigest(),"interiorStairInstances":len(interior_stair_parts),
    "shopInteriorSourceSha256":hashlib.sha256(shop_source.read_bytes()).hexdigest(),"shopInteriorInstances":len(shop_parts),
    "storeyFurnitureSourceSha256":hashlib.sha256(furniture_source.read_bytes()).hexdigest(),"storeyFurnitureInstances":len(furniture_parts),
    "stairPathSourceSha256":hashlib.sha256(stair_path_source.read_bytes()).hexdigest(),
    "roomOrnamentSourceSha256":hashlib.sha256(ornament_source.read_bytes()).hexdigest(),"roomOrnamentInstances":len(ornament_parts),
    "stairEnclosureSourceSha256":hashlib.sha256(enclosure_source.read_bytes()).hexdigest(),"stairEnclosureInstances":len(enclosure_parts),
    "stairRailSourceSha256":hashlib.sha256(rail_source.read_bytes()).hexdigest(),"stairRailInstances":len(rail_parts),
    "planterReliefInstances":len(planter_relief_parts),
    "upperInteriorSourceSha256":hashlib.sha256(upper_source.read_bytes()).hexdigest(),
    "upperInteriorInstances":len(upper_parts),"upperInteriorLights":len(upper_lamps),
    "groundInteriorSourceSha256":hashlib.sha256(ground_source.read_bytes()).hexdigest(),"groundInteriorInstances":len(ground_parts),
    "galleryArchSourceSha256":hashlib.sha256(gallery_source.read_bytes()).hexdigest(),
    "galleryArchInstances":len(gallery_parts),
    "palaceSourceSha256":hashlib.sha256(palace_source.read_bytes()).hexdigest(),"palaceInstances":len(palace_parts),
    "palazzoSourceSha256":hashlib.sha256(palazzo_source.read_bytes()).hexdigest(),"palazzoInstances":len(palazzo_parts),
    "palazzoLights":sum(p["feature"]=="interior-light" for p in palazzo_parts),
    "classicalSourceSha256":hashlib.sha256(classical_source.read_bytes()).hexdigest(),"classicalInstances":len(classical_parts),
    "classicalBatches":len(detail_groups),
    "boundarySourceSha256":hashlib.sha256(boundary_source.read_bytes()).hexdigest(),
    "boundaryParts":len(boundary_parts),"facadeRevision":facades["VERSION"],"facadeSourceSha256":hashlib.sha256(facade_source.read_bytes()).hexdigest(),
    "facadeFaces":len(facade_plan["faces"]),"facadeInstances":len(facade_plan["parts"]),"facadeBatches":len(facade_groups),
    "shopfronts":sum(p["feature"]=="shop-fascia" for p in facade_plan["parts"]),
    "lightingRevision":lighting["VERSION"],"localLightUnits":"Lumens",
    "facadeGripCount":facade_plan["gripCount"],
    "facadeGripCourses":sum(p["feature"]=="grip-course" for p in facade_plan["parts"]),
    "lightingSourceSha256":hashlib.sha256(lighting_source.read_bytes()).hexdigest(),
    "lanternSourceSha256":hashlib.sha256((root/"scripts/renaissance-lanterns.py").read_bytes()).hexdigest(),
    "plasterSourceSha256":hashlib.sha256(plaster_source.read_bytes()).hexdigest(),
    "waterSourceSha256":hashlib.sha256(water_source.read_bytes()).hexdigest(),
    "districtMeshSources":mesh_evidence["sources"],"districtMeshAssets":len(district_meshes),
    "residentialWindows":len(data.get("windows",[])),"residentialInstances":len(residential_parts),
    "residentialSourceSha256":hashlib.sha256(residential_source.read_bytes()).hexdigest(),
    "artRevision":8,"decorationActors":total_parts,"batchingDeferred":True,"nativeReview":"pending",
    "cityFeatures":{"fountainParts":sum(p["name"].startswith("Maskyr_City_Fountain") for p in parts),
        "streetLamps":sum(p.get("feature")=="lamp-post" and "LampPost" in p["name"] for p in parts),
        "arcadePillars":sum("PillarShaft" in p["name"] for p in parts),
        "marketStalls":sum("StallTable" in p["name"] for p in parts),
        "fountainStone":sum(p.get("feature")=="fountain-stone" for p in parts),
        "fountainTrim":sum(p.get("feature")=="fountain-trim" for p in parts),
        "fountainWater":sum(p.get("feature")=="fountain-water" for p in parts),
        "plazaLeaves":sum(p.get("feature")=="plaza-leaves" for p in parts),
        "plazaFlowers":sum(p.get("feature")=="plaza-flowers" for p in parts),
        "plazaDrainPieces":sum(p.get("feature")=="piazza-drain" for p in parts),
        "plazaCutStone":sum(p.get("feature")=="piazza-cut-stone" for p in parts),
        "stallCanvas":sum(p.get("feature")=="stall-canvas" for p in parts),

        "speakerPlatforms":sum(p.get("feature")=="speaker-platform" for p in parts),
        "stallGoods":sum(p.get("feature")=="stall-goods" for p in parts)},
    "renaissance":{"active":bool(kit_evidence),"packId":kit_evidence["packId"] if kit_evidence else None,
        "plannerSourceSha256":hashlib.sha256((root/"scripts/renaissance-map.py").read_bytes()).hexdigest(),
        "assets":len(kit_meshes),"climbAccents":sum(p["category"]=="climb" for p in kit_parts),
        "chimneys":sum(p["asset"]=="Chimney" for p in kit_parts),
        "palettes":sorted({p["palette"] for p in kit_parts if p.get("palette")}),
        "roofTints":len({c["tint"] for c in caps})},
    "surfaceSourceSha256":hashlib.sha256(surface_source.read_bytes()).hexdigest(),"surfaces":surface_evidence}),encoding="utf-8")
unreal.log("MASKYR_DISTRICT_DRESSING_GENERATED artRevision=8 parts=%d renaissance=%d batching_deferred=true nativeReview=pending"%
    (total_parts,len(kit_parts)))

