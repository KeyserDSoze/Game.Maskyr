"""Import the project-authored metric meshes into their generated folder."""
import hashlib
import json
from pathlib import Path
import unreal

NAMES={"FountainStone","FountainTrim","CanvasPrimary","CanvasSecondary","ArchStone","ArchGlass","WindowFoliage","WindowFlowers"}
SOURCES=("scripts/district-meshes.py","scripts/export-district-meshes.py")

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def validate(directory,root):
    directory=Path(directory).resolve()
    root=Path(root).resolve()
    manifest=json.loads((directory/"manifest.json").read_text(encoding="utf-8"))
    if manifest.get("version")!=1 or set(manifest.get("files",{}))!=NAMES:
        raise RuntimeError("District mesh manifest is incomplete")
    if manifest.get("sources")!={name:digest(root/name) for name in SOURCES}:
        raise RuntimeError("District mesh source evidence is stale")
    for name in sorted(NAMES):
        path=directory/(name+".fbx")
        if not path.is_file() or path.is_symlink() or digest(path)!=manifest["files"][name]:
            raise RuntimeError("District mesh file evidence is stale: "+name)
    return manifest

def ensure(directory,root):
    directory=Path(directory).resolve()
    manifest=validate(directory,root)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    result={}
    dest="/Game/Generated/DistrictMeshes"
    for name in sorted(NAMES):
        options=unreal.FbxImportUI()
        for prop,value in (("automated_import_should_detect_type",False),
            ("mesh_type_to_import",unreal.FBXImportType.FBXIT_STATIC_MESH),
            ("original_import_type",unreal.FBXImportType.FBXIT_STATIC_MESH),
            ("import_mesh",True),("import_as_skeletal",False),("import_animations",False),
            ("import_materials",False),("import_textures",False),("create_physics_asset",False)):
            options.set_editor_property(prop,value)
        task=unreal.AssetImportTask()
        for prop,value in (("filename",str(directory/(name+".fbx"))),("destination_path",dest),
            ("destination_name",name),("automated",True),("replace_existing",True),
            ("save",True),("factory",unreal.FbxFactory()),("options",options)):
            task.set_editor_property(prop,value)
        tools.import_asset_tasks([task])
        mesh=unreal.load_asset(dest+"/"+name)
        if not isinstance(mesh,unreal.StaticMesh):
            raise RuntimeError("District mesh import failed: "+name)
        # A material slot is required for per-instance stone and fabric overrides.
        default=unreal.load_asset("/Engine/EngineMaterials/DefaultMaterial")
        if not default:raise RuntimeError("Default material unavailable")
        mesh.set_editor_property("static_materials",[unreal.StaticMaterial(material_interface=default,material_slot_name="Surface")])
        if not assets.save_loaded_asset(mesh,only_if_is_dirty=False):
            raise RuntimeError("District mesh save failed: "+name)
        result[name]=mesh
    return result,manifest
