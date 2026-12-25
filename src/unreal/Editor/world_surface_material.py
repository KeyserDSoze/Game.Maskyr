"""Editor graph for the piazza's photographic surfaces (#323).

The maps are projected along the world axes, so every shape has the same texel scale
however it is stretched, and stone courses stay level on every wall.
"""
import unreal

# The directions of a face's texture U and V, chosen by the axis its normal points along.
AXIS_U="""float3 a = abs(N);
if (a.z >= a.x && a.z >= a.y) return float3(1, 0, 0);
if (a.x >= a.y) return float3(0, N.x > 0 ? -1 : 1, 0);
return float3(N.y > 0 ? 1 : -1, 0, 0);"""
AXIS_V="""float3 a = abs(N);
if (a.z >= a.x && a.z >= a.y) return float3(0, 1, 0);
return float3(0, 0, -1);"""
# The plan's tone stays the average colour; the photograph adds the variation.
ALBEDO="""float3 d = C / max(Mean, 0.004);
float l = dot(d, float3(0.2126, 0.7152, 0.0722));
return saturate(Tint * Share * lerp(float3(l, l, l), d, Chroma));"""
# DirectX normal maps: red runs along U, green along V. Added to the shape's normal so curves stay round.
NORMAL="""return normalize(N + T.x * U + T.y * V);"""

def import_texture(folder,name,file,setting,srgb):
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    path=folder+"/"+name
    if not assets.does_asset_exist(path):
        task=unreal.AssetImportTask()
        for prop,value in (("filename",str(file)),("destination_path",folder),("destination_name",name),
            ("automated",True),("replace_existing",False),("save",True)):
            task.set_editor_property(prop,value)
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    tex=unreal.load_asset(path)
    if not isinstance(tex,unreal.Texture2D):raise RuntimeError("Missing "+name)
    tex.set_editor_property("compression_settings",setting)
    tex.set_editor_property("srgb",srgb)
    if not assets.save_loaded_asset(tex,only_if_is_dirty=False):raise RuntimeError("Texture save failed")
    return tex

def ensure(files,means,settings,chroma,prefix,folder):
    """{family: material} from {family:{channel:path}}; settings is {family:(period_cm,share)}."""
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    compression=unreal.TextureCompressionSettings

    materials={}
    for family,maps in files.items():
        color_map=import_texture(folder,"T_"+prefix+family+"Color",maps["Color"],compression.TC_DEFAULT,True)
        rough_map=import_texture(folder,"T_"+prefix+family+"Roughness",maps["Roughness"],compression.TC_MASKS,False)
        normal_map=import_texture(folder,"T_"+prefix+family+"Normal",maps["Normal"],compression.TC_NORMALMAP,False)
        name="M_"+prefix+family;path=folder+"/"+name
        if assets.does_asset_exist(path):
            materials[family]=unreal.load_asset(path)
            continue
        material=tools.create_asset(name,folder,unreal.Material,unreal.MaterialFactoryNew())
        if not material:raise RuntimeError("Material creation failed")
        material.set_editor_property("tangent_space_normal",False)

        def node(cls,x,y):
            n=edit.create_material_expression(material,cls,x,y)
            if not n:raise RuntimeError("Expression failed")
            return n
        def connect(a,out,b,into):
            if not edit.connect_material_expressions(a,out,b,into):raise RuntimeError("Connection failed "+into)
        def output(n,prop):
            if not edit.connect_material_property(n,"",prop):raise RuntimeError("Output failed")
        def scalar(label,value,y):
            n=node(unreal.MaterialExpressionScalarParameter,-1300,y)
            n.set_editor_property("parameter_name",label);n.set_editor_property("default_value",value);return n
        def vector(label,value,y):
            n=node(unreal.MaterialExpressionVectorParameter,-1300,y)
            n.set_editor_property("parameter_name",label)
            n.set_editor_property("default_value",unreal.LinearColor(value[0],value[1],value[2],1));return n
        def both(cls,a,b,x,y):
            n=node(cls,x,y);connect(a,"",n,"A");connect(b,"",n,"B");return n
        def custom(label,code,kind,sources,x,y):
            n=node(unreal.MaterialExpressionCustom,x,y)
            inputs=[]
            for into,_,_ in sources:
                item=unreal.CustomInput();item.set_editor_property("input_name",into);inputs.append(item)
            n.set_editor_property("description",label)
            n.set_editor_property("output_type",kind)
            n.set_editor_property("inputs",inputs)
            n.set_editor_property("code",code)
            for into,source,out in sources:connect(source,out,n,into)
            return n
        def sample(tex,sampler,uv,y):
            n=node(unreal.MaterialExpressionTextureSample,-400,y)
            n.set_editor_property("texture",tex)
            n.set_editor_property("sampler_type",sampler)
            connect(uv,"",n,"Coordinates");return n

        period,share=settings[family]
        float3=unreal.CustomMaterialOutputType.CMOT_FLOAT3
        position=node(unreal.MaterialExpressionWorldPosition,-1300,900)
        normal=node(unreal.MaterialExpressionVertexNormalWS,-1300,1100)
        axis_u=custom("MaskyrAxisU",AXIS_U,float3,(("N",normal,""),),-1100,900)
        axis_v=custom("MaskyrAxisV",AXIS_V,float3,(("N",normal,""),),-1100,1100)
        # World position stays in engine nodes, which handle its large-world precision.
        along=both(unreal.MaterialExpressionAppendVector,
            both(unreal.MaterialExpressionDotProduct,position,axis_u,-900,900),
            both(unreal.MaterialExpressionDotProduct,position,axis_v,-900,1100),-750,1000)
        uv=both(unreal.MaterialExpressionDivide,along,scalar("Period",period,1300),-600,1000)

        color=sample(color_map,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR,uv,0)
        rough=sample(rough_map,unreal.MaterialSamplerType.SAMPLERTYPE_MASKS,uv,300)
        bumps=sample(normal_map,unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL,uv,600)

        albedo=custom("MaskyrAlbedo",ALBEDO,float3,(("C",color,"RGB"),("Mean",vector("Mean",means[family],0),"RGB"),
            ("Tint",vector("Color",(.5,.5,.5),200),"RGB"),("Share",scalar("Share",share,400),""),
            ("Chroma",scalar("Chroma",chroma,500),"")),0,0)
        roughness=node(unreal.MaterialExpressionMultiply,0,300)
        connect(scalar("Roughness",.9,600),"",roughness,"A");connect(rough,"R",roughness,"B")
        world_normal=custom("MaskyrNormal",NORMAL,float3,(("N",normal,""),("T",bumps,"RGB"),
            ("U",axis_u,""),("V",axis_v,"")),0,600)
        output(albedo,unreal.MaterialProperty.MP_BASE_COLOR)
        output(roughness,unreal.MaterialProperty.MP_ROUGHNESS)
        output(world_normal,unreal.MaterialProperty.MP_NORMAL)
        output(scalar("Metallic",0.,700),unreal.MaterialProperty.MP_METALLIC)
        edit.recompile_material(material)
        edit.get_statistics(material)  # Waits for the shader compiler, so a failure reaches the log.
        if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Material save failed")
        materials[family]=material
    return materials
