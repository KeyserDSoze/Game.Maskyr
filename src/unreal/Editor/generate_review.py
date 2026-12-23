"""Generate versioned review maps using the actual runtime study stage."""
import unreal
import runpy
from pathlib import Path

runpy.run_path(str(Path(__file__).with_name("generate_materials.py")))
level = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
assets = unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)

def make_map(path, crowd, cameras):
    if assets.does_asset_exist(path):
        raise RuntimeError("Review map exists; remove only the generated map explicitly before regeneration.")
    if not level.new_level(path):
        raise RuntimeError("Could not create " + path)
    stage = actors.spawn_actor_from_class(unreal.MaskyrStudyStage, unreal.Vector())
    if not stage:
        raise RuntimeError("Native study stage unavailable")
    stage.set_actor_label("Maskyr shared runtime presentation")
    stage.set_editor_property("review", True)
    stage.set_editor_property("review_crowd", crowd)
    sun=actors.spawn_actor_from_class(unreal.DirectionalLight,unreal.Vector(0,0,800),unreal.Rotator(-55,-35,0))
    light=sun.get_editor_property("light_component")
    light.set_editor_property("mobility",unreal.ComponentMobility.MOVABLE)
    light.set_editor_property("intensity",4.0)
    light.set_editor_property("light_color",unreal.Color(r=255,g=230,b=200,a=255))
    sky=actors.spawn_actor_from_class(unreal.SkyLight,unreal.Vector(0,0,500))
    sky.get_editor_property("light_component").set_editor_property("mobility",unreal.ComponentMobility.MOVABLE)
    actors.spawn_actor_from_class(unreal.SkyAtmosphere,unreal.Vector())
    actors.spawn_actor_from_class(unreal.PlayerStart,unreal.Vector(-650,-550,150))
    for name,pos,target in cameras:
        rotation=unreal.MathLibrary.find_look_at_rotation(unreal.Vector(*pos),unreal.Vector(*target))
        test=actors.spawn_actor_from_class(unreal.ScreenshotFunctionalTest,unreal.Vector(*pos),rotation)
        if not test:
            raise RuntimeError("Screenshot test actor unavailable")
        test.set_actor_label(name)
        test.set_editor_property("test_label",name)
        options=test.get_editor_property("screenshot_options")
        options.set_editor_property("resolution",unreal.Vector2D(1280,720))
        options.set_editor_property("delay",3.0)
        options.set_editor_property("frame_delay",60)
        options.set_editor_property("maximum_local_error",0.02)
        options.set_editor_property("maximum_global_error",0.01)
        test.set_editor_property("screenshot_options",options)
        test.set_editor_property("camera_cut_on_screenshot_prep",True)
    if not level.save_current_level():
        raise RuntimeError("Could not save " + path)

# Refuse partial overwrites of both maps before changing either.
for path in ("/Game/Generated/MaskyrReviewV2", "/Game/Generated/MaskyrCrowdReviewV2"):
    if assets.does_asset_exist(path):
        raise RuntimeError("Generated V2 review maps already exist; use clean workspace")
make_map("/Game/Generated/MaskyrReviewV2", False, [
    ("MaskyrReview_Overview",(-1800,-1600,1300),(0,0,80)),
    ("MaskyrReview_Courtyard",(-800,-700,240),(0,0,110)),
    ("MaskyrReview_Characters",(0,-950,200),(0,-400,125)),
    ("MaskyrReview_Fountain",(450,-480,300),(0,0,90)),
    ("MaskyrReview_Facade",(-600,-400,180),(-980,-400,260)),
])
make_map("/Game/Generated/MaskyrCrowdReviewV2", True, [
    ("MaskyrReview_Crowd",(-1300,-1100,1150),(0,0,70)),
    ("MaskyrReview_Smoke",(850,50,280),(420,300,100)),
])
unreal.log("MASKYR_REVIEW_GENERATED")
