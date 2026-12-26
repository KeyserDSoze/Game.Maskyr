"""Import the Quaternius Renaissance characters, textures and clips with one shared 65-bone skeleton."""
import hashlib
import json
import os
import runpy
from pathlib import Path
import unreal

root=Path(__file__).resolve().parents[3]
plan=runpy.run_path(str(root/"scripts/renaissance-characters.py"))
plan["validate"]()
folder=Path(os.environ["MASKYR_RENAISSANCE_CHARACTER_FBX"]).resolve()
textures=Path(os.environ["MASKYR_RENAISSANCE_CHARACTER_TEXTURES"]).resolve()
report=Path(os.environ["MASKYR_RENAISSANCE_CHARACTER_REPORT"])
pack=plan["PACK"]
meshroot="/Game/Maskyr/Characters/"+pack
animroot="/Game/Maskyr/Animations/"+pack
textureroot=meshroot+"/Textures"
materialroot=meshroot+"/Materials"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
tools=unreal.AssetToolsHelpers.get_asset_tools()
edit=unreal.MaterialEditingLibrary
if assets.does_directory_exist(meshroot) or assets.does_directory_exist(animroot):
    raise RuntimeError("Preserve the existing Renaissance character pack; clear generated graphics first")
manifest=json.loads((textures/"manifest.json").read_text())
files=[folder/("SK_"+n+".fbx") for n in plan["NAMES"]]+[folder/("A_"+c+".fbx") for c in plan["CLIPS"]]
if any(not p.is_file() or p.stat().st_size==0 for p in files):raise RuntimeError("Incomplete Renaissance FBX pack")
if any(name not in manifest["textures"] for name in plan["textures"](textures).keys()):raise RuntimeError("Incomplete texture manifest")

def import_texture(name):
    entry=manifest["textures"][name]
    path=textures/entry["file"]
    if hashlib.sha256(path.read_bytes()).hexdigest()!=entry["sha256"]:raise RuntimeError("Texture hash mismatch: "+name)
    task=unreal.AssetImportTask()
    for prop,value in (("filename",str(path)),("destination_path",textureroot),("destination_name","T_Char_"+name),
        ("automated",True),("replace_existing",False),("save",True)):
        task.set_editor_property(prop,value)
    tools.import_asset_tasks([task])
    texture=unreal.load_asset(textureroot+"/T_Char_"+name)
    if not isinstance(texture,unreal.Texture2D):raise RuntimeError("Texture import failed: "+name)
    color=name.endswith("Base") or "_Base" in name or name.startswith("Skin_") and not name.endswith(("Normal","Rough"))
    if name.endswith("Normal"):texture.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_NORMALMAP);texture.set_editor_property("srgb",False)
    elif name.endswith(("Rough","ORM")):texture.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_MASKS);texture.set_editor_property("srgb",False)
    else:texture.set_editor_property("srgb",True)
    if not assets.save_loaded_asset(texture,only_if_is_dirty=False):raise RuntimeError("Texture save failed: "+name)
    return texture

used=sorted({v for i in plan["IDENTITIES"] for spec in plan["slot_textures"](i).values() for k,v in spec.items() if k!="tint"})
imported={name:import_texture(name) for name in used}

def make_base(slot):
    material=tools.create_asset("M_Char_"+slot,materialroot,unreal.Material,unreal.MaterialFactoryNew())
    if not material:raise RuntimeError("Character material failed: "+slot)
    material.set_editor_property("used_with_skeletal_mesh",True)
    def sample(parameter,y,kind):
        node=edit.create_material_expression(material,unreal.MaterialExpressionTextureSampleParameter2D,-500,y)
        node.set_editor_property("parameter_name",parameter);node.set_editor_property("sampler_type",kind)
        node.set_editor_property("texture",imported[next(iter(imported))])
        return node
    def bind(node,output,prop):
        if not edit.connect_material_property(node,output,prop):raise RuntimeError("Character material connection failed: "+slot)
    color=sample("BaseColor",0,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
    if slot!="Eyes":
        if slot.startswith("Hair"):
            material.set_editor_property("blend_mode",unreal.BlendMode.BLEND_MASKED)
            material.set_editor_property("two_sided",True)
        tint=edit.create_material_expression(material,unreal.MaterialExpressionVectorParameter,-500,-200)
        tint.set_editor_property("parameter_name","Tint");tint.set_editor_property("default_value",unreal.LinearColor(1,1,1,1))
        tinted=edit.create_material_expression(material,unreal.MaterialExpressionMultiply,-200,0)
        if not edit.connect_material_expressions(color,"RGB",tinted,"A") or not edit.connect_material_expressions(tint,"RGB",tinted,"B"):
            raise RuntimeError("Hair tint connection failed")
        bind(tinted,"",unreal.MaterialProperty.MP_BASE_COLOR)
        if slot.startswith("Hair"):bind(color,"A",unreal.MaterialProperty.MP_OPACITY_MASK)
    else:
        bind(color,"RGB",unreal.MaterialProperty.MP_BASE_COLOR)
    bind(sample("Normal",300,unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL),"",unreal.MaterialProperty.MP_NORMAL)
    if slot=="Outfit":
        orm=sample("ORM",600,unreal.MaterialSamplerType.SAMPLERTYPE_MASKS)
        # Cloth and leather read black without reflection probes, so the pack's metallic channel is not used.
        bind(orm,"R",unreal.MaterialProperty.MP_AMBIENT_OCCLUSION);bind(orm,"G",unreal.MaterialProperty.MP_ROUGHNESS)
    elif slot=="Skin":
        bind(sample("Rough",600,unreal.MaterialSamplerType.SAMPLERTYPE_MASKS),"R",unreal.MaterialProperty.MP_ROUGHNESS)
    else:
        constant=edit.create_material_expression(material,unreal.MaterialExpressionConstant,-500,600)
        constant.set_editor_property("r",.25 if slot=="Eyes" else .7)
        bind(constant,"",unreal.MaterialProperty.MP_ROUGHNESS)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Character material save failed: "+slot)
    return material

bases={slot:make_base(slot) for slot in plan["SLOTS"]}

def make_instance(identity,slot):
    spec=plan["slot_textures"](identity)[slot]
    instance=tools.create_asset(f"MI_{identity['name']}_{slot}",meshroot+"/"+identity["name"],unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
    if not instance:raise RuntimeError("Character instance failed: "+slot)
    edit.set_material_instance_parent(instance,bases[slot])
    for parameter,key in (("BaseColor","base"),("Normal","normal"),("ORM","orm"),("Rough","rough")):
        if key in spec:edit.set_material_instance_texture_parameter_value(instance,parameter,imported[spec[key]])
    if "tint" in spec:edit.set_material_instance_vector_parameter_value(instance,"Tint",unreal.LinearColor(*spec["tint"],1))
    if not assets.save_loaded_asset(instance,only_if_is_dirty=False):raise RuntimeError("Character instance save failed")
    return instance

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
    result=unreal.load_asset(dest+"/"+path.stem+"."+path.stem)
    if not isinstance(result,unreal.SkeletalMesh if mesh else unreal.AnimSequence):
        raise RuntimeError("Expected imported asset missing: "+path.stem)
    return result

skeleton=None
record={"characters":{},"animations":{}}
for identity in plan["IDENTITIES"]:
    name=identity["name"]
    mesh=import_one(folder/("SK_"+name+".fbx"),meshroot+"/"+name,unreal.FBXImportType.FBXIT_SKELETAL_MESH,skeleton)
    linked=mesh.get_editor_property("skeleton")
    if not isinstance(linked,unreal.Skeleton):raise RuntimeError("Missing skeleton: "+name)
    if skeleton and linked.get_path_name()!=skeleton.get_path_name():raise RuntimeError("Rig mismatch: "+name)
    if skeleton is None:
        skeleton=linked
        if not assets.save_loaded_asset(skeleton,only_if_is_dirty=False):raise RuntimeError("Skeleton save failed")
    if mesh.get_editor_property("skeleton").get_editor_property("bone_tree") is None:pass
    instances={slot:make_instance(identity,slot) for slot in plan["SLOTS"]}
    rebuilt=[];labels=[]
    for slot in mesh.get_editor_property("materials"):
        label=str(slot.get_editor_property("material_slot_name"))
        if label not in instances:raise RuntimeError(f"Unexpected material slot {label} on {name}")
        labels.append(label)
        # Array elements are temporary copies; rebuilt structs are the only assignment that persists.
        rebuilt.append(unreal.SkeletalMaterial(material_interface=instances[label],material_slot_name=slot.get_editor_property("material_slot_name")))
    if not rebuilt:raise RuntimeError("No material slots: "+name)
    mesh.set_editor_property("materials",rebuilt)
    if any(s.get_editor_property("material_interface") is None for s in mesh.get_editor_property("materials")):
        raise RuntimeError("Character material assignment did not persist: "+name)
    if not assets.save_loaded_asset(mesh,only_if_is_dirty=False):raise RuntimeError("Character mesh save failed: "+name)
    height=mesh.get_bounds().box_extent.z*2
    if not 150<height<220:raise RuntimeError(f"Unexpected character height {height} for {name}")
    record["characters"][name]={"asset":mesh.get_path_name(),"slots":labels,"height":round(height,1)}
for clip in plan["CLIPS"]:
    asset=import_one(folder/("A_"+clip+".fbx"),animroot,unreal.FBXImportType.FBXIT_ANIMATION,skeleton)
    if asset.get_editor_property("skeleton").get_path_name()!=skeleton.get_path_name() or not 0<asset.get_play_length()<=30:
        raise RuntimeError("Invalid animation: "+clip)
    record["animations"][clip]={"asset":asset.get_path_name(),"length":round(asset.get_play_length(),3),"source":plan["CLIPS"][clip][1]}
report.parent.mkdir(parents=True,exist_ok=True)
report.write_text(json.dumps({"version":plan["VERSION"],"pack":pack,"skeleton":skeleton.get_path_name(),
    "license":"CC0-1.0","author":"Quaternius and Mesh2Motion","buildSha256":{p:hashlib.sha256((root/p).read_bytes()).hexdigest() for p in
    ("scripts/renaissance-characters.py","scripts/mesh2motion.py","scripts/glb_meshopt.py","art/characters/renaissance/build_pack.py","art/characters/renaissance/retarget.py")},"textureSha256":{k:v["sha256"] for k,v in manifest["textures"].items()},
    "fbxSha256":{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in files},**record},indent=2),encoding="utf-8")
unreal.log("MASKYR_RENAISSANCE_CHARACTERS_IMPORTED characters=%d animations=%d"%(len(record["characters"]),len(record["animations"])))
