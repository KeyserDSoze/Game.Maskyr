"""Import the explicitly selected Quaternius CC0 FBX modules for district presentation."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import unreal

root=Path(__file__).resolve().parents[3]
planner=runpy.run_path(str(root/"scripts/renaissance-map.py"))
folder=Path(os.environ["MASKYR_RENAISSANCE_FBX"]).resolve()
report=Path(os.environ["MASKYR_RENAISSANCE_REPORT"])
dest="/Game/Generated/RenaissanceKit"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
if assets.does_directory_exist(dest):
    raise RuntimeError("Preserve the existing Renaissance kit or clear generated graphics first")
if not folder.is_dir() or folder.is_symlink():
    raise RuntimeError("Renaissance source directory is invalid")
files=[folder/name for name in planner["asset_files"]()]
if len(files)!=len(set(files)) or any(not p.is_file() or p.is_symlink() or p.stat().st_size==0 for p in files):
    raise RuntimeError("Incomplete Quaternius Renaissance FBX selection")

tools=unreal.AssetToolsHelpers.get_asset_tools()
edit=unreal.MaterialEditingLibrary
textures=folder.parent/"Textures"
material_dir=dest+"/Materials"
# Quaternius UVs address these atlas-free trim textures; replacing them with unrelated tiling PBR looks like rust.
SPEC={
    "Plaster":{"base":"Plaster_BaseColor","normal":"Plaster_Normal","orm":"Plaster_ORM"},
    "Brick":{"base":"Brick_BaseColor","normal":"Brick_Normal","rough":"Brick_Roughness"},
    "RedBrick":{"base":"RedBrick_BaseColor","normal":"Brick_Normal","rough":"Brick_Roughness"},
    "UnevenBrick":{"base":"UnevenBrick_BaseColor","normal":"UnevenBrick_Normal","rough":"UnevenBrick_Roughness"},
    "RoundTiles":{"base":"RoundTiles_BaseColor","normal":"RoundTiles_Normal","rough":"RoundTiles_Roughness"},
    "WoodTrim":{"base":"WoodTrim_BaseColor","normal":"WoodTrim_Normal","orm":"WoodTrim_ORM"},
    "WoodTrim_Wear":{"base":"WoodTrim_BaseColor","normal":"WoodTrim_Normal","orm":"WoodTrim_ORM"},
    "RockTrim":{"base":"RockTrim_BaseColor","normal":"RockTrim_Normal","orm":"RockTrim_ORM"},
    "Vine":{"leaf":"VineLeaf"},
    "WindowGlass":{"glass":True},
}
needed=sorted({v for spec in SPEC.values() for v in spec.values() if isinstance(v,str)})
texture_files={name:textures/("T_"+name+".png") for name in needed}
if any(not p.is_file() or p.is_symlink() or p.stat().st_size==0 for p in texture_files.values()):
    raise RuntimeError("Incomplete Quaternius texture selection")
texture_hashes={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in texture_files.values()}
for name,path in texture_files.items():
    task=unreal.AssetImportTask()
    for prop,value in (("filename",str(path)),("destination_path",material_dir),("destination_name","T_Kit_"+name),
        ("automated",True),("replace_existing",False),("save",True)):
        task.set_editor_property(prop,value)
    tools.import_asset_tasks([task])
    texture=unreal.load_asset(material_dir+"/T_Kit_"+name)
    if not isinstance(texture,unreal.Texture2D):raise RuntimeError("Texture import failed: "+name)
    texture.set_editor_property("srgb",name.endswith("BaseColor") or name=="VineLeaf")
    if name.endswith("Normal"):texture.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_NORMALMAP)
    elif not (name.endswith("BaseColor") or name=="VineLeaf"):
        texture.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_MASKS)
    if not assets.save_loaded_asset(texture,only_if_is_dirty=False):raise RuntimeError("Texture save failed: "+name)

def build_material(name,spec):
    material=tools.create_asset("M_Kit_"+name,material_dir,unreal.Material,unreal.MaterialFactoryNew())
    if not material:raise RuntimeError("Kit material failed: "+name)
    def sample(texture,y,kind):
        node=edit.create_material_expression(material,unreal.MaterialExpressionTextureSample,-400,y)
        node.set_editor_property("texture",unreal.load_asset(material_dir+"/T_Kit_"+texture))
        node.set_editor_property("sampler_type",kind)
        return node
    def bind(node,output,prop):
        if not edit.connect_material_property(node,output,prop):raise RuntimeError("Kit material connection failed: "+name)
    if spec.get("glass"):
        color=edit.create_material_expression(material,unreal.MaterialExpressionVectorParameter,-400,0)
        color.set_editor_property("parameter_name","Color");color.set_editor_property("default_value",unreal.LinearColor(.045,.032,.022,1))
        bind(color,"",unreal.MaterialProperty.MP_BASE_COLOR)
        rough=edit.create_material_expression(material,unreal.MaterialExpressionConstant,-400,200)
        rough.set_editor_property("r",.6);bind(rough,"",unreal.MaterialProperty.MP_ROUGHNESS)
        # A rough dark pane with a faint warm glow reads as a lit room; the glossy version mirrored the white sky.
        glow=edit.create_material_expression(material,unreal.MaterialExpressionVectorParameter,-400,400)
        glow.set_editor_property("parameter_name","Glow");glow.set_editor_property("default_value",unreal.LinearColor(.28,.15,.06,1))
        bind(glow,"",unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    elif "leaf" in spec:
        leaf=sample(spec["leaf"],0,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
        material.set_editor_property("blend_mode",unreal.BlendMode.BLEND_MASKED)
        material.set_editor_property("two_sided",True)
        bind(leaf,"RGB",unreal.MaterialProperty.MP_BASE_COLOR);bind(leaf,"A",unreal.MaterialProperty.MP_OPACITY_MASK)
    else:
        base_sample=sample(spec["base"],0,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
        # A neutral-white Tint lets one material serve every palette through cheap material instances.
        tint=edit.create_material_expression(material,unreal.MaterialExpressionVectorParameter,-650,-150)
        tint.set_editor_property("parameter_name","Tint");tint.set_editor_property("default_value",unreal.LinearColor(1,1,1,1))
        tinted=edit.create_material_expression(material,unreal.MaterialExpressionMultiply,-100,0)
        if not edit.connect_material_expressions(base_sample,"RGB",tinted,"A") or not edit.connect_material_expressions(tint,"RGB",tinted,"B"):
            raise RuntimeError("Kit tint connection failed: "+name)
        bind(tinted,"",unreal.MaterialProperty.MP_BASE_COLOR)
        bind(sample(spec["normal"],300,unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL),"",unreal.MaterialProperty.MP_NORMAL)
        if "orm" in spec:
            orm=sample(spec["orm"],600,unreal.MaterialSamplerType.SAMPLERTYPE_MASKS)
            bind(orm,"R",unreal.MaterialProperty.MP_AMBIENT_OCCLUSION);bind(orm,"G",unreal.MaterialProperty.MP_ROUGHNESS)
        else:
            bind(sample(spec["rough"],600,unreal.MaterialSamplerType.SAMPLERTYPE_MASKS),"R",unreal.MaterialProperty.MP_ROUGHNESS)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Kit material save failed: "+name)
    return material

kit_materials={name:build_material(name,spec) for name,spec in SPEC.items()}
# Longest labels first so WoodTrim_Wear is not mistaken for WoodTrim.
ordered=sorted(kit_materials,key=len,reverse=True)
manifest={}
hashes={}
for path in files:
    task=unreal.AssetImportTask()
    options=unreal.FbxImportUI()
    options.set_editor_property("automated_import_should_detect_type",False)
    options.set_editor_property("mesh_type_to_import",unreal.FBXImportType.FBXIT_STATIC_MESH)
    options.set_editor_property("original_import_type",unreal.FBXImportType.FBXIT_STATIC_MESH)
    options.set_editor_property("import_mesh",True)
    options.set_editor_property("import_as_skeletal",False)
    options.set_editor_property("import_animations",False)
    options.set_editor_property("import_materials",False)
    options.set_editor_property("import_textures",False)
    options.set_editor_property("create_physics_asset",False)
    task.set_editor_property("filename",str(path))
    task.set_editor_property("destination_path",dest)
    task.set_editor_property("destination_name",path.stem)
    task.set_editor_property("automated",True)
    task.set_editor_property("replace_existing",False)
    task.set_editor_property("save",True)
    task.set_editor_property("factory",unreal.FbxFactory())
    task.set_editor_property("options",options)
    tools.import_asset_tasks([task])
    asset=unreal.load_asset(dest+"/"+path.stem+"."+path.stem)
    if not isinstance(asset,unreal.StaticMesh):
        raise RuntimeError("Expected imported static mesh missing: "+path.stem)
    new_slots=[]
    for slot in asset.get_editor_property("static_materials"):
        label=(str(slot.get_editor_property("imported_material_slot_name"))+" "+str(slot.get_editor_property("material_slot_name"))).lower()
        match=next((n for n in ordered if n.lower() in label),None)
        # The tower finial's iron ornaments have no texture of their own; dark stone trim reads as wrought iron at this size.
        if match is None and "metalornaments" in label:match="RockTrim"
        if match is None:raise RuntimeError("Unmapped Quaternius material slot: "+label)
        # Array elements are temporary copies; rebuilt structs are the only assignment that persists.
        new_slots.append(unreal.StaticMaterial(material_interface=kit_materials[match],
            material_slot_name=slot.get_editor_property("material_slot_name")))
    asset.set_editor_property("static_materials",new_slots)
    check=[s.get_editor_property("material_interface") for s in asset.get_editor_property("static_materials")]
    if not check or any(m is None or m.get_name().startswith("WorldGrid") for m in check):
        raise RuntimeError("Kit material assignment did not persist: "+path.stem)
    if not assets.save_loaded_asset(asset,only_if_is_dirty=False):raise RuntimeError("Kit mesh save failed: "+path.stem)
    manifest[path.name]=asset.get_path_name()
    hashes[path.name]=hashlib.sha256(path.read_bytes()).hexdigest()

pack=hashlib.sha256(json.dumps(hashes,sort_keys=True).encode()).hexdigest()[:16]
report.parent.mkdir(parents=True,exist_ok=True)
report.write_text(json.dumps({
    "version":3,"artRevision":8,"packId":pack,"plannerVersion":planner["VERSION"],
    "textureSha256":texture_hashes,"materials":sorted(kit_materials),
    "source":"https://quaternius.itch.io/medieval-village-megakit",
    "author":"Quaternius",
    "license":"CC0-1.0",
    "licenseEvidence":"https://creativecommons.org/publicdomain/zero/1.0/",
    "sourceDirectory":str(folder),"sourceSha256":hashes,"assets":manifest
},indent=2),encoding="utf-8")
unreal.log("MASKYR_RENAISSANCE_KIT_IMPORTED assets=%d pack=%s"%(len(manifest),pack))
