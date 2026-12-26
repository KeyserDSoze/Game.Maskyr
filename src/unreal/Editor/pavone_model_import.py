"""Editor import of the prepared 3D props (#324): a mesh with its levels of detail and a material each."""
from pathlib import Path
import runpy
import unreal

surfaces=runpy.run_path(str(Path(__file__).with_name("world_surface_material.py")))
# Share of the triangles kept, and the screen size at which each level takes over.
LODS=((1.,1.),(.35,.2),(.12,.07))

def ensure(ready,lock,prefix,folder):
    """{name: (mesh, material, size in cm, bounding box centre in cm)} from pavone-models' `prepared`."""
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    compression=unreal.TextureCompressionSettings

    textures={}
    for name,files in ready.items():
        base="T_"+prefix+name
        textures[name]={
            "Color":surfaces["import_texture"](folder,base+"Color",files["Color"],compression.TC_DEFAULT,True),
            "Normal":surfaces["import_texture"](folder,base+"Normal",files["Normal"],compression.TC_NORMALMAP,False),
            "Surface":surfaces["import_texture"](folder,base+"Surface",files["Surface"],compression.TC_MASKS,False)}

    def create(name,cls,factory):
        path=folder+"/"+name
        asset=unreal.load_asset(path) if assets.does_asset_exist(path) else tools.create_asset(name,folder,cls,factory)
        if not asset:raise RuntimeError("Asset creation failed: "+name)
        return asset

    def parent_material():
        name="M_"+prefix+"Prop";path=folder+"/"+name
        if assets.does_asset_exist(path):return unreal.load_asset(path)
        material=create(name,unreal.Material,unreal.MaterialFactoryNew())
        first=textures[next(iter(textures))]
        def node(cls,y):
            n=edit.create_material_expression(material,cls,-400,y)
            if not n:raise RuntimeError("Expression failed")
            return n
        def sample(role,sampler,y):
            n=node(unreal.MaterialExpressionTextureSampleParameter2D,y)
            n.set_editor_property("parameter_name",role)
            n.set_editor_property("texture",first[role])
            n.set_editor_property("sampler_type",sampler)
            return n
        def output(n,out,prop):
            if not edit.connect_material_property(n,out,prop):raise RuntimeError("Output failed")
        color=sample("Color",unreal.MaterialSamplerType.SAMPLERTYPE_COLOR,0)
        normal=sample("Normal",unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL,300)
        # Green is roughness in both the packed maps and the plain roughness ones; blue is metal.
        surface=sample("Surface",unreal.MaterialSamplerType.SAMPLERTYPE_MASKS,600)
        metalness=node(unreal.MaterialExpressionScalarParameter,900)
        metalness.set_editor_property("parameter_name","Metalness")
        metalness.set_editor_property("default_value",1.)
        metal=node(unreal.MaterialExpressionMultiply,750)
        for source,out,into in ((surface,"B","A"),(metalness,"","B")):
            if not edit.connect_material_expressions(source,out,metal,into):raise RuntimeError("Connection failed")
        output(color,"RGB",unreal.MaterialProperty.MP_BASE_COLOR)
        output(normal,"RGB",unreal.MaterialProperty.MP_NORMAL)
        output(surface,"G",unreal.MaterialProperty.MP_ROUGHNESS)
        output(metal,"",unreal.MaterialProperty.MP_METALLIC)
        material.set_editor_property("used_with_instanced_static_meshes",True)
        edit.recompile_material(material)
        edit.get_statistics(material)  # Waits for the shader compiler, so a failure reaches the log.
        if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Material save failed")
        return material

    def simplify(name,mesh):
        options=unreal.StaticMeshReductionOptions()
        options.set_editor_property("auto_compute_lod_screen_size",False)
        options.set_editor_property("reduction_settings",[unreal.StaticMeshReductionSettings(
            percent_triangles=share,screen_size=screen) for share,screen in LODS])
        try:
            # -run=pythonscript loads the mesh editor's module after the editor made its subsystems, so
            # there may be no instance (#352). Its functions keep no state: one made here does the same.
            meshes=(unreal.get_editor_subsystem(unreal.StaticMeshEditorSubsystem)
                    or unreal.new_object(unreal.StaticMeshEditorSubsystem))
            if meshes.set_lods(mesh,options)!=len(LODS):raise RuntimeError("the levels were not made")
        except Exception as error:
            # They only save work far away: not worth losing the whole rebuild for.
            unreal.log_warning("MASKYR_PIAZZA_LODS_MISSING %s keeps full detail at every distance: %s"%(name,error))

    def import_mesh(name,file):
        asset="SM_"+prefix+name
        options=unreal.FbxImportUI()
        for prop,value in (("automated_import_should_detect_type",False),
            ("mesh_type_to_import",unreal.FBXImportType.FBXIT_STATIC_MESH),
            ("original_import_type",unreal.FBXImportType.FBXIT_STATIC_MESH),
            ("import_mesh",True),("import_as_skeletal",False),("import_animations",False),
            ("import_materials",False),("import_textures",False),("create_physics_asset",False)):
            options.set_editor_property(prop,value)
        task=unreal.AssetImportTask()
        for prop,value in (("filename",str(file)),("destination_path",folder),("destination_name",asset),
            ("automated",True),("replace_existing",True),("save",True),("factory",unreal.FbxFactory()),("options",options)):
            task.set_editor_property(prop,value)
        tools.import_asset_tasks([task])
        mesh=unreal.load_asset(folder+"/"+asset)
        if not isinstance(mesh,unreal.StaticMesh):raise RuntimeError("Model import failed: "+name)
        return mesh

    parent=parent_material()
    result={}
    for name,files in ready.items():
        mesh=import_mesh(name,files["fbx"])
        material=create("MI_"+prefix+name,unreal.MaterialInstanceConstant,unreal.MaterialInstanceConstantFactoryNew())
        edit.set_material_instance_parent(material,parent)
        for role,texture in textures[name].items():
            edit.set_material_instance_texture_parameter_value(material,role,texture)
        edit.set_material_instance_scalar_parameter_value(material,"Metalness",1. if lock[name]["packed"] else 0.)
        mesh.set_editor_property("static_materials",[unreal.StaticMaterial(material_interface=material,material_slot_name="Surface")])
        simplify(name,mesh)
        for asset in (material,mesh):
            if not assets.save_loaded_asset(asset,only_if_is_dirty=False):raise RuntimeError("Model save failed: "+name)
        box=mesh.get_bounding_box()
        low,high=box.get_editor_property("min"),box.get_editor_property("max")
        size=(high.x-low.x,high.y-low.y,high.z-low.z)
        # A wrong unit or swapped axis would make giants or lie the model on its side.
        if any(abs(value-metres*100)>metres*10+1 for value,metres in zip(size,lock[name]["size_m"])):
            raise RuntimeError("Model %s imported as %s cm, expected %s m"%(name,size,lock[name]["size_m"]))
        result[name]=(mesh,material,size,((high.x+low.x)/2,(high.y+low.y)/2,(high.z+low.z)/2))
    return result
