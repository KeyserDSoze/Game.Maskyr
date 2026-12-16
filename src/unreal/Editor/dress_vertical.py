"""Apply surface dressing to a previously generated canonical map; no gameplay collision."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import tempfile
import unreal

root=Path(__file__).resolve().parents[3]
source=root/"scripts/district-dressing.py"
planner=runpy.run_path(str(source))
kit_planner=runpy.run_path(str(root/"scripts/renaissance-map.py"))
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
# Optional assets are not in the always-cook directory. Only map references cook them.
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
district_materials["Timber"]=families["Timber"]
meshes={
    "Cube":unreal.load_asset("/Engine/BasicShapes/Cube.Cube"),
    "Cylinder":unreal.load_asset("/Engine/BasicShapes/Cylinder.Cylinder"),
    "Sphere":unreal.load_asset("/Engine/BasicShapes/Sphere.Sphere"),
    "Cone":unreal.load_asset("/Engine/BasicShapes/Cone.Cone")
}
if not base or not all(meshes.values()):raise RuntimeError("Generate materials and load the district primitive set first")
kit_source=os.environ.get("MASKYR_RENAISSANCE_KIT")
kit_evidence=None
kit_meshes={}
kit_parts=[]
if kit_source:
    source_folder=Path(kit_source).resolve()
    evidence_path=root/"TestResults/Unreal/renaissance/import.json"
    if not evidence_path.is_file():raise RuntimeError("Renaissance kit import evidence missing")
    kit_evidence=json.loads(evidence_path.read_text(encoding="utf-8-sig"))
    if kit_evidence.get("version")!=1 or kit_evidence.get("artRevision")!=6 or kit_evidence.get("plannerVersion")!=kit_planner["VERSION"]:
        raise RuntimeError("Renaissance kit evidence version mismatch")
    if Path(kit_evidence.get("sourceDirectory","")).resolve()!=source_folder:
        raise RuntimeError("Renaissance kit evidence points to another source")
    expected={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in
        [source_folder/name for name in kit_planner["asset_files"]()]}
    if kit_evidence.get("sourceSha256")!=expected or set(kit_evidence.get("assets",{}))!=set(expected):
        raise RuntimeError("Renaissance kit source evidence is stale")
    for name,asset_path in kit_evidence["assets"].items():
        mesh=unreal.load_asset(asset_path)
        if not isinstance(mesh,unreal.StaticMesh):raise RuntimeError("Imported Renaissance mesh missing: "+name)
        kit_meshes[name]=mesh
    kit_parts=kit_planner["plan"](data)
    parts=[p for p in parts if p.get("box")==0]
tools=unreal.AssetToolsHelpers.get_asset_tools()
materials={}
for name,color in planner["TONES"].items():
    path="/Game/Generated/Materials/MI_Dress_"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset("MI_Dress_"+name,"/Game/Generated/Materials",unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not m:raise RuntimeError("Missing dressing material")
    family="Timber" if name=="Timber" else "Textile" if name in ("Ochre","Sage","Terracotta") else "Limestone"
    pbr_tones={"Limestone","Sandstone","Mortar","Paving","PlasterCream","PlasterOchre","PlasterRose","PlasterSage","RoofTile"}
    if name in pbr_tones:
        parent=district_materials["Roofing" if name=="RoofTile" else "Paving" if name=="Paving" else "Masonry"]
    else:
        parent=base if name in ("Iron","Water") else families[family]
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,parent)
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",2.)
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*color,1))
    roughness=.22 if name=="Water" else .72 if name=="Iron" else .82 if name.startswith("Plaster") or name=="RoofTile" else .86
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",roughness)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Material save failed")
    materials[name]=m
# A separate material instance per canonical box avoids stretching one texture
# over the 80m ground plane. Geometry and collision are untouched.
for a in canonical:
    i=int(a.get_actor_label().rsplit("_",1)[1]);size=data["boxes"][i]["size"]
    family,tile=surface["surface_plan"](i,size)
    name="MI_District3_Box_%02d"%i
    path=district_folder+"/"+name
    m=unreal.load_asset(path)
    if not m:
        m=tools.create_asset(name,district_folder,unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not isinstance(m,unreal.MaterialInstanceConstant):raise RuntimeError("Missing canonical surface instance")
    unreal.MaterialEditingLibrary.set_material_instance_parent(m,district_materials[family])
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Tile",tile)
    tint=(.72,.63,.52) if family=="Masonry" else (.72,.72,.69) if family=="Paving" else (.25,.16,.10)
    unreal.MaterialEditingLibrary.set_material_instance_vector_parameter_value(m,"Color",unreal.LinearColor(*tint,1))
    unreal.MaterialEditingLibrary.set_material_instance_scalar_parameter_value(m,"Roughness",.95)
    if not assets.save_loaded_asset(m,only_if_is_dirty=False):raise RuntimeError("Canonical surface save failed")
    a.get_editor_property("static_mesh_component").set_material(0,m)
    a.set_actor_hidden_in_game(bool(kit_evidence) and i>0)
old=[a for a in existing if a.get_actor_label().startswith(
    ("Maskyr_Dress_","Maskyr_Market_","Maskyr_City_","Maskyr_DressBatch_","Maskyr_Renaissance_"))]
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
    shape=p.get("shape","Cube")
    if shape not in meshes:raise RuntimeError("Unapproved district primitive: "+str(shape))
    component.set_static_mesh(meshes[shape])
    component.set_collision_profile_name("NoCollision")
    component.set_collision_enabled(unreal.CollisionEnabled.NO_COLLISION)
    component.set_editor_property("can_ever_affect_navigation",False)
    component.set_material(0,materials[p["tone"]])
    component.set_mobility(unreal.ComponentMobility.STATIC)
    # Thin overlays should not add hundreds of shadow casters.
    component.set_editor_property("cast_shadow",False)
    a.set_actor_scale3d(unreal.Vector(*p["size"]))
    if "rotation" in p:a.set_actor_rotation(unreal.Rotator(*p["rotation"]),False)
    if a.get_actor_enable_collision() or component.get_collision_enabled()!=unreal.CollisionEnabled.NO_COLLISION:
        raise RuntimeError("Visual detail unexpectedly collides")
def kit_material(asset,name):
    if asset.startswith("Roof"):return materials["RoofTile"]
    if asset.startswith("Floor"):return materials["Paving"]
    if asset.startswith("WallBrick"):
        return materials["PlasterRose" if "_South_" in name else "Sandstone"]
    if asset.startswith("Wall"):
        tone="PlasterSage" if "_East_" in name or "_North_" in name else "PlasterCream"
        return materials[tone]
    if asset=="Vine":return materials["Sage"]
    if asset in ("Door","Shutters","Balcony","Support","Crate","Wagon"):return materials["Timber"]
    if asset=="Border" or asset=="Stairs":return materials["Limestone"]
    if asset=="Chimney":return materials["Sandstone"]
    return materials["Limestone"]
for p in kit_parts:
    file=kit_planner["ASSETS"][p["asset"]]
    a=actors.spawn_actor_from_class(unreal.StaticMeshActor,unreal.Vector(*(n*100 for n in p["location"])))
    if not a:raise RuntimeError("Renaissance kit spawn failed")
    a.set_actor_label(p["name"])
    a.set_actor_enable_collision(False)
    component=a.get_editor_property("static_mesh_component")
    mesh=kit_meshes[file]
    component.set_static_mesh(mesh)
    component.set_collision_profile_name("NoCollision")
    component.set_collision_enabled(unreal.CollisionEnabled.NO_COLLISION)
    component.set_editor_property("can_ever_affect_navigation",False)
    material=kit_material(p["asset"],p["name"])
    for slot in range(mesh.get_num_sections(0)):component.set_material(slot,material)
    component.set_mobility(unreal.ComponentMobility.STATIC)
    component.set_editor_property("cast_shadow",p["category"]!="interior")
    a.set_actor_scale3d(unreal.Vector(*p["scale"]))
    a.set_actor_rotation(unreal.Rotator(*p["rotation"]),False)
    if a.get_actor_enable_collision() or component.get_collision_enabled()!=unreal.CollisionEnabled.NO_COLLISION:
        raise RuntimeError("Renaissance kit actor unexpectedly collides")
if not level.save_current_level():raise RuntimeError("Dressing save failed")
total_parts=len(parts)+len(kit_parts)
report.write_text(json.dumps({"version":planner["VERSION"],"layoutSha256":digest,"sourceSha256":hashlib.sha256(source.read_bytes()).hexdigest(),
    "decorations":total_parts,"primitiveDecorations":len(parts),"renaissanceDecorations":len(kit_parts),
    "canonicalBoxes":33,"canonicalLinks":geometry["links"],"collisionFree":True,
    "artRevision":6 if kit_evidence else 5,"decorationActors":total_parts,"batchingDeferred":True,
    "nativeReview":"pending","cityFeatures":{"roads":sum(p.get("feature")=="StreetSurface" for p in parts),
        "facades":4,
        "fountainParts":sum(p.get("assembly","").startswith("fountain-") for p in parts),
        "streetLamps":sum(p.get("assembly")=="lamp-post" for p in parts),
        "windowFrames":sum(p.get("assembly")=="window-frame" for p in parts)},
    "renaissance":{"active":bool(kit_evidence),"packId":kit_evidence["packId"] if kit_evidence else None,
        "plannerSourceSha256":hashlib.sha256((root/"scripts/renaissance-map.py").read_bytes()).hexdigest(),
        "assets":len(kit_meshes),"climbAccents":sum(p["category"]=="climb" for p in kit_parts)},
    "surfaceSourceSha256":hashlib.sha256(surface_source.read_bytes()).hexdigest(),"surfaces":surface_evidence}),encoding="utf-8")
unreal.log("MASKYR_DISTRICT_DRESSING_GENERATED artRevision=%d parts=%d renaissance=%d batching_deferred=true nativeReview=pending"%
    (6 if kit_evidence else 5,total_parts,len(kit_parts)))
