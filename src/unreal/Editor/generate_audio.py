"""Import the synthetic study sounds, then whatever the audio folder of the project holds."""
from pathlib import Path
import runpy
import tempfile
import unreal

root=Path(__file__).resolve().parents[3]
generate=runpy.run_path(str(root / "scripts/unreal-audio.py"))["generate"]
own_files=runpy.run_path(str(root / "scripts/user-audio.py"))["plan"]
destination="/Game/Generated/Audio"
assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)


def bring(file,folder,name,looping,replace):
    path=folder+"/"+name
    if replace or not assets.does_asset_exist(path):
        task=unreal.AssetImportTask()
        task.set_editor_property("filename",str(file))
        task.set_editor_property("destination_path",folder)
        task.set_editor_property("destination_name",name)
        task.set_editor_property("automated",True)
        task.set_editor_property("replace_existing",replace)
        task.set_editor_property("save",True)
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
    sound=unreal.load_asset(path)
    if not isinstance(sound,unreal.SoundWave):
        raise RuntimeError("Missing sound "+name)
    sound.set_editor_property("looping",looping)
    if not assets.save_loaded_asset(sound,only_if_is_dirty=False):
        raise RuntimeError("Cannot save sound "+name)


# A bad file stops the build here, before anything has changed.
own=own_files(root / "audio")
with tempfile.TemporaryDirectory() as work:
    for name,file in generate(Path(work)).items():
        bring(file,destination,name,not name.startswith(("Step","Talk","Cue")),False)
# The player's own sounds mirror the folder, so a removed file leaves the game too.
mine=destination+"/User"
if assets.does_directory_exist(mine) and not assets.delete_directory(mine):
    raise RuntimeError("Cannot clear "+mine)
for file,name,looping in own:
    bring(file,mine,name,looping,True)
unreal.log("MASKYR_AUDIO_GENERATED own="+str(len(own)))
