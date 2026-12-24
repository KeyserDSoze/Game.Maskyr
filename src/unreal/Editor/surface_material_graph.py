"""Shared editor graph for tileable color, direct-X normal and roughness textures."""
import unreal

def ensure_surface_materials(files,kinds,prefix,folder="/Game/Generated/Materials",period=None):
    """With a period in centimetres the maps follow world X/Y instead of each mesh's UVs."""
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    for name,file in files.items():
        path=folder+"/"+name
        if not assets.does_asset_exist(path):
            task=unreal.AssetImportTask()
            for prop,value in (("filename",str(file)),("destination_path",folder),("destination_name",name),
                ("automated",True),("replace_existing",False),("save",True)):
                task.set_editor_property(prop,value)
            tools.import_asset_tasks([task])
        tex=unreal.load_asset(path)
        if not isinstance(tex,unreal.Texture2D):raise RuntimeError("Missing "+name)
        tex.set_editor_property("srgb",name.endswith("Color"))
        if name.endswith("Normal"):tex.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_NORMALMAP)
        if not assets.save_loaded_asset(tex,only_if_is_dirty=False):raise RuntimeError("Texture save failed")
    materials={}
    for kind in kinds:
        name="M_"+prefix+kind;path=folder+"/"+name
        if assets.does_asset_exist(path):
            material=unreal.load_asset(path)
            if not isinstance(material,unreal.Material):raise RuntimeError("Unexpected surface material type")
            materials[kind]=material
            continue
        material=tools.create_asset(name,folder,unreal.Material,unreal.MaterialFactoryNew())
        if not material:raise RuntimeError("Material creation failed")
        def node(cls,x,y):
            n=edit.create_material_expression(material,cls,x,y)
            if not n:raise RuntimeError("Expression failed")
            return n
        def connect(a,out,b,inp):
            if not edit.connect_material_expressions(a,out,b,inp):raise RuntimeError("Connection failed "+inp)
        def output(n,prop):
            if not edit.connect_material_property(n,"",prop):raise RuntimeError("Output failed")
        def param(cls,label,value,y):
            n=node(cls,-850,y);n.set_editor_property("parameter_name",label);n.set_editor_property("default_value",value);return n
        tint=param(unreal.MaterialExpressionVectorParameter,"Color",unreal.LinearColor(.5,.5,.5,1),0)
        rough=param(unreal.MaterialExpressionScalarParameter,"Roughness",.9,200)
        metal=param(unreal.MaterialExpressionScalarParameter,"Metallic",0.,400)
        tile=param(unreal.MaterialExpressionScalarParameter,"Tile",2.,600)
        if period:
            world=node(unreal.MaterialExpressionWorldPosition,-1050,800)
            plane=node(unreal.MaterialExpressionComponentMask,-850,800)
            for channel in ("r","g","b","a"):plane.set_editor_property(channel,channel in ("r","g"))
            connect(world,"",plane,"")
            size=param(unreal.MaterialExpressionScalarParameter,"Period",float(period),950)
            scale=node(unreal.MaterialExpressionDivide,-600,800)
            connect(plane,"",scale,"A");connect(size,"",scale,"B")
        else:
            uv=node(unreal.MaterialExpressionTextureCoordinate,-850,800)
            scale=node(unreal.MaterialExpressionMultiply,-600,700)
            connect(uv,"",scale,"A");connect(tile,"",scale,"B")
        def texture(channel,y,sampler):
            n=node(unreal.MaterialExpressionTextureSample,-350,y)
            n.set_editor_property("texture",unreal.load_asset(folder+"/T_"+prefix+kind+channel))
            n.set_editor_property("sampler_type",sampler)
            connect(scale,"",n,"Coordinates");return n
        c=texture("Color",0,unreal.MaterialSamplerType.SAMPLERTYPE_COLOR)
        r=texture("Roughness",300,unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
        n=texture("Normal",600,unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL)
        cm=node(unreal.MaterialExpressionMultiply,0,0);connect(tint,"RGB",cm,"A");connect(c,"RGB",cm,"B")
        rm=node(unreal.MaterialExpressionMultiply,0,300);connect(rough,"",rm,"A");connect(r,"R",rm,"B")
        output(cm,unreal.MaterialProperty.MP_BASE_COLOR);output(rm,unreal.MaterialProperty.MP_ROUGHNESS)
        output(n,unreal.MaterialProperty.MP_NORMAL);output(metal,unreal.MaterialProperty.MP_METALLIC)
        edit.recompile_material(material)
        if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Material save failed")
        materials[kind]=material
    return materials
