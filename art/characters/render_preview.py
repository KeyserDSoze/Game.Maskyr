"""Render actual glTF model geometry in Blender, not concept art or synthetic reports."""
import math
from pathlib import Path
import sys
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parent
output=Path(sys.argv[sys.argv.index("--")+1]).resolve()
output.mkdir(parents=True,exist_ok=True)
if any(output.glob("*.png")):raise RuntimeError("Use a fresh preview directory")

def light(name,position,energy,size,color):
    bpy.ops.object.light_add(type="AREA",location=position)
    lamp=bpy.context.object
    lamp.name=name
    lamp.data.energy=energy
    lamp.data.shape="DISK"
    lamp.data.size=size
    lamp.data.color=color
    lamp.rotation_euler=(Vector((0,0,1.0))-lamp.location).to_track_quat("-Z","Y").to_euler()

for name in ("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.render.fps=30
    if "FINISHED" not in bpy.ops.import_scene.gltf(filepath=str(ROOT/(name+".gltf"))):
        raise RuntimeError("Cannot load model")
    rig=next(o for o in scene.objects if o.type=="ARMATURE")
    rig.animation_data_clear()
    for b in rig.pose.bones:b.matrix_basis.identity()
    bpy.context.view_layer.update()
    world=bpy.data.worlds.new("Review world")
    world.use_nodes=True
    world.node_tree.nodes["Background"].inputs[0].default_value=(.16,.19,.23,1)
    world.node_tree.nodes["Background"].inputs[1].default_value=.5
    scene.world=world
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015))
    material=bpy.data.materials.new("Review floor")
    material.diffuse_color=(.19,.18,.16,1)
    bpy.context.object.data.materials.append(material)
    light("Key",(-3,-4,4),850,4,(1,.86,.72))
    light("Fill",(3,-2,2.4),500,3,(.72,.82,1))
    light("Rim",(0,3,3.8),1000,3,(1,.94,.84))
    bpy.ops.object.camera_add(location=(3,-5,2.1))
    camera=bpy.context.object
    camera.data.type="ORTHO"
    camera.data.ortho_scale=2.35
    scene.camera=camera
    scene.render.engine="CYCLES"
    scene.cycles.samples=32
    scene.render.resolution_x=850
    scene.render.resolution_y=1100
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format="PNG"
    for label,position in (("front",(2,-5,1.6)),("back",(-2,5,1.6))):
        camera.location=position
        camera.rotation_euler=(Vector((0,0,1))-camera.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath=str(output/(name+"_"+label+".png"))
        bpy.ops.render.render(write_still=True)
        if not Path(scene.render.filepath).is_file():raise RuntimeError("Preview missing")
print("MASKYR_CHARACTER_PREVIEWS_OK images=16")
