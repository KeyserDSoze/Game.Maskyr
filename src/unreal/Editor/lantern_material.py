"""Warm emissive glass for the district's lanterns and daylit windows."""
import unreal

def ensure(name="M_DistrictLantern2",emission=(.90,.30,.045),glow_strength=2.5):
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    folder="/Game/Generated/Materials"
    material=unreal.load_asset(folder+"/"+name)
    if material:
        if not isinstance(material,unreal.Material):raise RuntimeError("Invalid lantern material")
        return material
    material=tools.create_asset(name,folder,unreal.Material,unreal.MaterialFactoryNew())
    if not material:raise RuntimeError("Lantern material creation failed")
    def node(cls,x,y):
        result=edit.create_material_expression(material,cls,x,y)
        if not result:raise RuntimeError("Lantern expression failed")
        return result
    def output(n,prop):
        if not edit.connect_material_property(n,"",prop):raise RuntimeError("Lantern output failed")
    color=node(unreal.MaterialExpressionVectorParameter,-600,0)
    color.set_editor_property("parameter_name","Color")
    color.set_editor_property("default_value",unreal.LinearColor(.80,.48,.19,1))
    output(color,unreal.MaterialProperty.MP_BASE_COLOR)
    rough=node(unreal.MaterialExpressionScalarParameter,-600,200)
    rough.set_editor_property("parameter_name","Roughness")
    rough.set_editor_property("default_value",.32)
    output(rough,unreal.MaterialProperty.MP_ROUGHNESS)
    strength=node(unreal.MaterialExpressionScalarParameter,-600,400)
    strength.set_editor_property("parameter_name","GlowStrength")
    strength.set_editor_property("default_value",glow_strength)
    # The emission is explicit and independent of the surface tint.
    flame=node(unreal.MaterialExpressionConstant3Vector,-600,600)
    flame.set_editor_property("constant",unreal.LinearColor(*emission,1))
    glow=node(unreal.MaterialExpressionMultiply,-250,350)
    if not edit.connect_material_expressions(flame,"",glow,"A") or not edit.connect_material_expressions(strength,"",glow,"B"):
        raise RuntimeError("Lantern glow connection failed")
    output(glow,unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Lantern material save failed")
    return material
