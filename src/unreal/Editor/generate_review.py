"""Run in the Unreal editor only. Generates a disposable versioned study map."""
import unreal

PATH = "/Game/Generated/MaskyrReviewV1"
level = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
assets = unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
if assets.does_asset_exist(PATH):
    raise RuntimeError("Review map exists; remove only the generated map explicitly before regeneration.")
if not level.new_level(PATH):
    raise RuntimeError("Could not create review map")
cube = unreal.load_asset("/Engine/BasicShapes/Cube.Cube")
sphere = unreal.load_asset("/Engine/BasicShapes/Sphere.Sphere")
if not cube or not sphere:
    raise RuntimeError("Engine study meshes unavailable")

def mesh(label, shape, loc, scale):
    actor = actors.spawn_actor_from_class(unreal.StaticMeshActor, unreal.Vector(*loc))
    if not actor:
        raise RuntimeError(label)
    actor.set_actor_label(label)
    actor.static_mesh_component.set_static_mesh(shape)
    actor.set_actor_scale3d(unreal.Vector(*scale))
    return actor

mesh("Courtyard floor", cube, (0, 0, -20), (24.4, 20.4, .4))
# Study silhouettes. Authoritative layout is owned by C#; this review map
# is not a collision source or a playable client map.
for x, y, w, d, h in [(0,0,2.8,2.8,1.2),(-9.8,-4,2.6,3,5),(9.8,-4,2.6,3,5),
                       (-9.8,4,2.6,3,5),(9.8,4,2.6,3,5),(-4.5,-7,2.4,1.4,1.1),(4.5,7,2.4,1.4,1.1),
                       (-12,0,.4,20.4,2),(12,0,.4,20.4,2),(0,-10,24.4,.4,2),(0,10,24.4,.4,2)]:
    mesh("Architecture", cube, (x*100,y*100,h*50), (w,d,h))
for i, (x,y) in enumerate([(-350,-350),(-100,-450),(150,-400),(400,-300)]):
    mesh("Study body %d" % i,cube,(x,y,90),(.46,.3,1.25))
    mesh("Study head %d" % i,sphere,(x,y,170),(.36,.36,.36))
sun=actors.spawn_actor_from_class(unreal.DirectionalLight,unreal.Vector(0,0,800),unreal.Rotator(-40,-35,0))
sun.get_editor_property("light_component").set_editor_property("intensity",4.0)
actors.spawn_actor_from_class(unreal.SkyLight,unreal.Vector(0,0,500))
actors.spawn_actor_from_class(unreal.SkyAtmosphere,unreal.Vector(0,0,0))
actors.spawn_actor_from_class(unreal.PlayerStart,unreal.Vector(-650,-550,150))
for name,pos,target in [
    ("MaskyrReview_Overview",(-1800,-1600,1300),(0,0,80)),
    ("MaskyrReview_Courtyard",(-800,-700,240),(0,0,110)),
    ("MaskyrReview_Characters",(0,-950,200),(0,-380,125))]:
    rotation=unreal.MathLibrary.find_look_at_rotation(unreal.Vector(*pos),unreal.Vector(*target))
    test=actors.spawn_actor_from_class(unreal.ScreenshotFunctionalTest,unreal.Vector(*pos),rotation)
    if not test:
        raise RuntimeError("Screenshot test actor unavailable")
    test.set_actor_label(name)
    test.set_editor_property("test_label",name)
    options=test.get_editor_property("screenshot_options")
    options.set_editor_property("resolution",unreal.Vector2D(1280,720))
    options.set_editor_property("delay",2.0)
    options.set_editor_property("frame_delay",30)
    options.set_editor_property("maximum_local_error",0.02)
    options.set_editor_property("maximum_global_error",0.01)
    test.set_editor_property("screenshot_options",options)
    test.set_editor_property("camera_cut_on_screenshot_prep",True)
if not level.save_current_level():
    raise RuntimeError("Could not save review map")
unreal.log("MASKYR_REVIEW_GENERATED")
