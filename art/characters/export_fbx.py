"""Blender background conversion of project-owned glTF sources, one common rig.

Run: blender --background --factory-startup --python-exit-code 1 --python export_fbx.py -- OUTPUT_DIRECTORY
Generated FBX files are local build outputs, not the source of truth.
"""
import math
import sys
from pathlib import Path
import bpy

ROOT=Path(__file__).resolve().parent
NAMES=("noble","alchemist","mercenary","phantom")
EXPANDED="--social-catalog" in sys.argv[sys.argv.index("--")+2:]
if EXPANDED:NAMES+=("merchant","scholar","artisan","pilgrim")
CLIPS=("idle","walk","run","strike","hit","down","respawn","parry","climb","jump","stun")
if EXPANDED:CLIPS+=("talk_idle","talk_walk")
output=Path(sys.argv[sys.argv.index("--")+1]).resolve()
output.mkdir(parents=True,exist_ok=True)
if any(output.glob("*.fbx")):
    raise RuntimeError("Use a fresh FBX output directory")
signature=None

def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]

def export(path,animated):
    result=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,
        object_types={"ARMATURE","MESH"},axis_forward="-Y",axis_up="Z",
        apply_unit_scale=True,add_leaf_bones=False,armature_nodetype="NULL",
        bake_anim=animated,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,bake_anim_simplify_factor=0.0,mesh_smooth_type="FACE")
    if "FINISHED" not in result or not path.is_file() or path.stat().st_size==0:
        raise RuntimeError("FBX export failed")

for name in NAMES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
    scene.render.fps=30
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1
    if "FINISHED" not in bpy.ops.import_scene.gltf(filepath=str(ROOT/("social-motion.gltf" if EXPANDED and name=="noble" else name+".gltf"))):
        raise RuntimeError("glTF import failed")
    imported=bpy.context.selected_objects
    rigs=[o for o in imported if o.type=="ARMATURE"]
    meshes=[o for o in imported if o.type=="MESH"]
    if len(rigs)!=1 or not meshes:raise RuntimeError("Expected one armature and skinned geometry")
    rig=rigs[0]
    rig.name="MaskyrRig"
    bones=tuple((b.name,b.parent.name if b.parent else "",tuple(round(x,5) for x in b.head_local)) for b in rig.data.bones)
    if len(bones)<21 or (signature is not None and bones!=signature):
        raise RuntimeError("Incompatible shared rig")
    signature=bones
    for mesh in meshes:
        if not any(m.type=="ARMATURE" and m.object==rig for m in mesh.modifiers):
            raise RuntimeError("Unskinned imported mesh")
    for material in list(bpy.data.materials):material.name=name+"_"+material.name
    actions=list(bpy.data.actions)
    animation=rig.animation_data_create()
    for track in list(animation.nla_tracks):animation.nla_tracks.remove(track)
    animation.action=None
    for b in rig.pose.bones:b.matrix_basis.identity()
    select([rig,*meshes])
    export(output/("SK_"+name+".fbx"),False)
    if name!="noble":continue
    for clip in CLIPS:
        matches=[a for a in actions if a.name.lower()==clip or a.name.lower().startswith(clip+"_") or a.name.lower().startswith(clip+".")]
        if len(matches)!=1:raise RuntimeError("Missing or ambiguous action: "+clip)
        action=matches[0]
        animation.action=action
        if hasattr(action,"slots") and len(action.slots):
            if len(action.slots)!=1:raise RuntimeError("Ambiguous animation slot")
            animation.action_slot=action.slots[0]
        start,end=action.frame_range
        scene.frame_start=math.floor(start)
        scene.frame_end=math.ceil(end)
        if scene.frame_end<=scene.frame_start:raise RuntimeError("Invalid clip duration")
        scene.frame_set(scene.frame_start)
        select([rig])
        export(output/("A_"+clip+".fbx"),True)
print(f"MASKYR_FBX_EXPORT_OK meshes={len(NAMES)} animations={len(CLIPS)}")
