"""Generate an opaque, animated fountain water material for the district."""
import unreal

FOLDER="/Game/Generated/DistrictSurfaces"

def ensure(normal_file):
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    normal_path=FOLDER+"/T_Fountain1_Normal"
    if not assets.does_asset_exist(normal_path):
        task=unreal.AssetImportTask()
        for prop,value in (("filename",str(normal_file)),("destination_path",FOLDER),
            ("destination_name","T_Fountain1_Normal"),("automated",True),("replace_existing",False),("save",True)):
            task.set_editor_property(prop,value)
        tools.import_asset_tasks([task])
    normal=unreal.load_asset(normal_path)
    if not isinstance(normal,unreal.Texture2D):raise RuntimeError("Missing fountain normal")
    normal.set_editor_property("srgb",False)
    normal.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_NORMALMAP)
    if not assets.save_loaded_asset(normal,only_if_is_dirty=False):raise RuntimeError("Fountain normal save failed")
    path=FOLDER+"/M_FountainWater1"
    if assets.does_asset_exist(path):
        material=unreal.load_asset(path)
        if not isinstance(material,unreal.Material):raise RuntimeError("Unexpected fountain material")
        return material
    material=tools.create_asset("M_FountainWater1",FOLDER,unreal.Material,unreal.MaterialFactoryNew())
    if not material:raise RuntimeError("Fountain material creation failed")
    def node(cls,x,y):
        result=edit.create_material_expression(material,cls,x,y)
        if not result:raise RuntimeError("Fountain material expression failed")
        return result
    def connect(a,out,b,pin):
        if not edit.connect_material_expressions(a,out,b,pin):raise RuntimeError("Fountain connection failed: "+pin)
    def output(n,prop):
        if not edit.connect_material_property(n,"",prop):raise RuntimeError("Fountain output failed")
    samples=[]
    for i,(sx,sy) in enumerate(((.035,.012),(-.018,.024))):
        pan=node(unreal.MaterialExpressionPanner,-800,i*350)
        pan.set_editor_property("speed_x",sx);pan.set_editor_property("speed_y",sy)
        pan.set_editor_property("fractional_part",True)
        sample=node(unreal.MaterialExpressionTextureSample,-500,i*350)
        sample.set_editor_property("texture",normal)
        sample.set_editor_property("sampler_type",unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL)
        connect(pan,"",sample,"Coordinates");samples.append(sample)
    combined=node(unreal.MaterialExpressionAdd,-200,0)
    connect(samples[0],"RGB",combined,"A");connect(samples[1],"RGB",combined,"B")
    normalized=node(unreal.MaterialExpressionNormalize,0,0)
    connect(combined,"",normalized,"")
    output(normalized,unreal.MaterialProperty.MP_NORMAL)
    color=node(unreal.MaterialExpressionVectorParameter,0,250)
    color.set_editor_property("parameter_name","Color")
    color.set_editor_property("default_value",unreal.LinearColor(.055,.16,.13,1))
    output(color,unreal.MaterialProperty.MP_BASE_COLOR)
    rough=node(unreal.MaterialExpressionScalarParameter,0,450)
    rough.set_editor_property("parameter_name","Roughness");rough.set_editor_property("default_value",.38)
    output(rough,unreal.MaterialProperty.MP_ROUGHNESS)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Fountain material save failed")
    return material
