"""Original procedural material inputs; no external textures or paid content."""
import unreal
import runpy
from pathlib import Path

DIRECTORY = "/Game/Generated/Materials"

def ensure_material(name, translucent=False):
    path = DIRECTORY + "/" + name
    assets = unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    if assets.does_asset_exist(path):
        material = unreal.load_asset(path)
        if not isinstance(material, unreal.Material):
            raise RuntimeError("Unexpected generated material type")
        return material
    tools = unreal.AssetToolsHelpers.get_asset_tools()
    material = tools.create_asset(name, DIRECTORY, unreal.Material, unreal.MaterialFactoryNew())
    if not material:
        raise RuntimeError("Cannot create " + name)
    edit = unreal.MaterialEditingLibrary

    def parameter(cls, label, value, prop, y):
        node = edit.create_material_expression(material, cls, -400, y)
        if not node:
            raise RuntimeError("Cannot create material parameter " + label)
        node.set_editor_property("parameter_name", label)
        node.set_editor_property("default_value", value)
        if not edit.connect_material_property(node, "", prop):
            raise RuntimeError("Cannot connect material parameter " + label)

    parameter(unreal.MaterialExpressionVectorParameter, "Color",
              unreal.LinearColor(.5, .5, .5, 1), unreal.MaterialProperty.MP_BASE_COLOR, 0)
    parameter(unreal.MaterialExpressionScalarParameter, "Roughness", .85,
              unreal.MaterialProperty.MP_ROUGHNESS, 150)
    parameter(unreal.MaterialExpressionScalarParameter, "Metallic", 0.,
              unreal.MaterialProperty.MP_METALLIC, 300)
    if translucent:
        material.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
        material.set_editor_property("two_sided", True)
        parameter(unreal.MaterialExpressionScalarParameter, "Opacity", .10,
                  unreal.MaterialProperty.MP_OPACITY, 450)
    edit.recompile_material(material)
    if not assets.save_loaded_asset(material, only_if_is_dirty=False):
        raise RuntimeError("Cannot save " + name)
    return material

ensure_material("M_MaskyrStudy")
ensure_material("M_MaskyrSmoke", True)
runpy.run_path(str(Path(__file__).with_name("generate_surface_detail.py")))
runpy.run_path(str(Path(__file__).with_name("generate_art_surfaces.py")))
runpy.run_path(str(Path(__file__).with_name("generate_portraits.py")))
# Clouds, stars and moon are a finish: without them the game keeps the plain sky.
try:
    runpy.run_path(str(Path(__file__).with_name("sky_material.py")))["ensure"]()
except Exception as error:
    unreal.log_warning("MASKYR_SKY_FAILED " + str(error))
    unreal.get_editor_subsystem(unreal.EditorAssetSubsystem).delete_asset(DIRECTORY + "/M_MaskyrSky")

def enable_actor_usages():
    """Skinned and instanced actors silently fall back to the engine grid material without these flags."""
    assets = unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    changed = 0
    for path in assets.list_assets(DIRECTORY, recursive=False, include_folder=False):
        material = unreal.load_asset(path)
        if not isinstance(material, unreal.Material):
            continue
        for flag in ("used_with_skeletal_mesh", "used_with_instanced_static_meshes", "used_with_morph_targets"):
            material.set_editor_property(flag, True)
        unreal.MaterialEditingLibrary.recompile_material(material)
        if not assets.save_loaded_asset(material, only_if_is_dirty=False):
            raise RuntimeError("Cannot save material usage: " + path)
        changed += 1
    if changed < 5:
        raise RuntimeError("Expected generated base and art materials")

enable_actor_usages()
unreal.log("MASKYR_MATERIALS_GENERATED")
