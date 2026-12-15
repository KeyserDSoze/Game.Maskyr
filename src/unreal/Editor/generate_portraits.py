"""Import original mesh-derived target portraits for the native HUD."""
import runpy
import tempfile
from pathlib import Path
import unreal
generate=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/character-portraits.py"))["generate"]
folder="/Game/Generated/Materials/PortraitsV2"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
tools=unreal.AssetToolsHelpers.get_asset_tools()
with tempfile.TemporaryDirectory() as work:
    for name,file in generate(work).items():
        path=folder+"/"+name
        if not assets.does_asset_exist(path):
            task=unreal.AssetImportTask()
            for prop,value in (("filename",str(file)),("destination_path",folder),("destination_name",name),
                ("automated",True),("replace_existing",False),("save",True)):
                task.set_editor_property(prop,value)
            tools.import_asset_tasks([task])
        tex=unreal.load_asset(path)
        if not isinstance(tex,unreal.Texture2D):raise RuntimeError("Missing portrait "+name)
        tex.set_editor_property("srgb",True)
        tex.set_editor_property("compression_settings",unreal.TextureCompressionSettings.TC_EDITOR_ICON)
        if not assets.save_loaded_asset(tex,only_if_is_dirty=False):raise RuntimeError("Portrait save failed")
unreal.log("MASKYR_PORTRAITS_GENERATED")
