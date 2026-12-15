"""Import deterministic original synthesized WAV studies."""
from pathlib import Path
import runpy
import tempfile
import unreal

generate=runpy.run_path(str(Path(__file__).resolve().parents[3] / "scripts/unreal-audio.py"))["generate"]
destination="/Game/Generated/Audio"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
with tempfile.TemporaryDirectory() as work:
    for name,file in generate(Path(work)).items():
        path=destination+"/"+name
        if not assets.does_asset_exist(path):
            task=unreal.AssetImportTask()
            task.set_editor_property("filename",str(file))
            task.set_editor_property("destination_path",destination)
            task.set_editor_property("destination_name",name)
            task.set_editor_property("automated",True)
            task.set_editor_property("replace_existing",False)
            task.set_editor_property("save",True)
            unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        sound=unreal.load_asset(path)
        if not isinstance(sound,unreal.SoundWave):
            raise RuntimeError("Missing generated sound "+name)
        sound.set_editor_property("looping",not name.startswith(("Step","Talk","Cue")))
        if not assets.save_loaded_asset(sound,only_if_is_dirty=False):
            raise RuntimeError("Cannot save generated sound "+name)
unreal.log("MASKYR_AUDIO_GENERATED")
