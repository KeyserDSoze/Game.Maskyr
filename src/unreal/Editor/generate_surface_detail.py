"""Generate original tileable maps and a versioned material graph; never overwrite approved assets."""
import runpy
import tempfile
from pathlib import Path
import unreal

generate=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/unreal-materials.py"))["generate"]
directory="/Game/Generated/Materials"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
tools=unreal.AssetToolsHelpers.get_asset_tools()
with tempfile.TemporaryDirectory() as work:
    for name,file in generate(Path(work)).items():
        path=directory+"/"+name
        if not assets.does_asset_exist(path):
            task=unreal.AssetImportTask()
            for prop,value in (("filename",str(file)),("destination_path",directory),
                               ("destination_name",name),("automated",True),("replace_existing",False),("save",True)):
                task.set_editor_property(prop,value)
            tools.import_asset_tasks([task])
        tex=unreal.load_asset(path)
        if not isinstance(tex,unreal.Texture2D):
            raise RuntimeError("Missing surface map "+name)
        tex.set_editor_property("srgb",name=="DetailColor")
        if name=="DetailNormal":
            tex.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_NORMALMAP)
        if not assets.save_loaded_asset(tex,only_if_is_dirty=False):
            raise RuntimeError("Cannot save texture "+name)

name="M_MaskyrStudyDetailV3"
path=directory+"/"+name
if not assets.does_asset_exist(path):
    material=tools.create_asset(name,directory,unreal.Material,unreal.MaterialFactoryNew())
    if not material:
        raise RuntimeError("Material creation failed")
    edit=unreal.MaterialEditingLibrary
    def node(cls,x,y):
        result=edit.create_material_expression(material,cls,x,y)
        if not result:raise RuntimeError("Material expression creation failed")
        return result
    def connect(a,out,b,inp):
        if not edit.connect_material_expressions(a,out,b,inp):raise RuntimeError("Material expression connection failed")
    def output(n,prop):
        if not edit.connect_material_property(n,"",prop):raise RuntimeError("Material output connection failed")
    color=node(unreal.MaterialExpressionVectorParameter,-700,0)
    color.set_editor_property("parameter_name","Color")
    color.set_editor_property("default_value",unreal.LinearColor(.5,.5,.5,1))
    rough=node(unreal.MaterialExpressionScalarParameter,-700,250)
    rough.set_editor_property("parameter_name","Roughness");rough.set_editor_property("default_value",.85)
    metal=node(unreal.MaterialExpressionScalarParameter,-700,500)
    metal.set_editor_property("parameter_name","Metallic");metal.set_editor_property("default_value",0.)
    def texture(name,y,sampler):
        t=node(unreal.MaterialExpressionTextureSample,-700,y)
        t.set_editor_property("texture",unreal.load_asset(directory+"/"+name))
        t.set_editor_property("sampler_type",sampler)
        return t
    c=texture("DetailColor",100,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
    r=texture("DetailRoughness",350,unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
    n=texture("DetailNormal",650,unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL)
    cm=node(unreal.MaterialExpressionMultiply,-300,0);connect(color,"RGB",cm,"A");connect(c,"RGB",cm,"B")
    rm=node(unreal.MaterialExpressionMultiply,-300,250);connect(rough,"",rm,"A");connect(r,"R",rm,"B")
    output(cm,unreal.MaterialProperty.MP_BASE_COLOR)
    output(rm,unreal.MaterialProperty.MP_ROUGHNESS)
    output(metal,unreal.MaterialProperty.MP_METALLIC)
    output(n,unreal.MaterialProperty.MP_NORMAL)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):
        raise RuntimeError("Cannot save detail material")
unreal.log("MASKYR_DETAIL_V3_GENERATED")
