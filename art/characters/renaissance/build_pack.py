"""Assemble the Renaissance characters (players and townsfolk) and their clips from the CC0 Quaternius packs
and the CC0 Mesh2Motion clips.

Run: blender --background --factory-startup --python-exit-code 1 --python build_pack.py -- OUTPUT_DIRECTORY [--preview PNG_DIRECTORY]
All Quaternius rigs share one 65-bone skeleton, so outfits, hair and their animations need no retargeting.
Mesh2Motion rigs name the same bones, so retarget.py only copies their orientations.
Generated FBX files are local build outputs; sources stay under ignored art/local/.
"""
import math
import os
import runpy
import sys
import tempfile
from pathlib import Path
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[3]
plan=runpy.run_path(str(ROOT/"scripts/renaissance-characters.py"))
plan["validate"]()
m2m=runpy.run_path(str(ROOT/"scripts/mesh2motion.py"))
meshopt=runpy.run_path(str(ROOT/"scripts/glb_meshopt.py"))
retarget=runpy.run_path(str(Path(__file__).with_name("retarget.py")))
argv=sys.argv[sys.argv.index("--")+1:]
output=Path(argv[0]).resolve()
preview=Path(argv[argv.index("--preview")+1]).resolve() if "--preview" in argv else None
SRC=Path(os.environ.get("MASKYR_CHARACTER_SOURCE",str(ROOT/"art/local/characters"))).resolve()
BASE=SRC/"UniversalBaseCharacters-Standard/Universal Base Characters[Standard]"
OUTFITS=SRC/"ModularOutfitsFantasy-Standard/Modular Character Outfits - Fantasy[Standard]/Exports/glTF (Godot-Unreal)/Modular Parts"
UAL={"UAL1":SRC/"UniversalAnimationLibrary-Standard/Universal Animation Library[Standard]/Unreal-Godot/UAL1_Standard.glb",
     "UAL2":SRC/"UniversalAnimationLibrary2-Standard/Universal Animation Library 2[Standard]/Unreal-Godot/UAL2_Standard.glb"}
TEXTURES=SRC/"textures"
output.mkdir(parents=True,exist_ok=True)
if any(output.glob("*.fbx")):raise RuntimeError("Use a fresh FBX output directory")

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.render.fps=30
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1
    return scene

def new_objects(call):
    before=set(bpy.data.objects)
    call()
    return [o for o in bpy.data.objects if o not in before]

def import_gltf(path):
    if not path.is_file():raise RuntimeError("Missing source: "+str(path))
    return new_objects(lambda:bpy.ops.import_scene.gltf(filepath=str(path)))

def alive(objects):
    live=[]
    for o in objects:
        try:
            if o.name in bpy.data.objects:live.append(o)
        except ReferenceError:
            pass
    return live

def delete(objects):
    for o in alive(objects):bpy.data.objects.remove(o,do_unlink=True)

def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]

def skin_to(rig,mesh):
    mesh.parent=rig
    mesh.matrix_parent_inverse.identity()
    for mod in list(mesh.modifiers):
        if mod.type=="ARMATURE":mesh.modifiers.remove(mod)
    mod=mesh.modifiers.new("Armature","ARMATURE")
    mod.object=rig
    if mesh.data.shape_keys:mesh.shape_key_clear()

def slot_for(material):
    name=material.name.lower() if material else ""
    for key,slot in (("superhero","Skin"),("eyes","Eyes"),("hair_1","Hair1"),("hair_2","Hair2"),("peasant","Outfit"),("ranger","Outfit")):
        if key in name:return slot
    raise RuntimeError("Unmapped material: "+name)

def make_material(slot,identity):
    spec=plan["slot_textures"](identity)[slot]
    material=bpy.data.materials.new(slot)
    material.use_nodes=True
    bsdf=material.node_tree.nodes["Principled BSDF"]
    node=material.node_tree.nodes.new("ShaderNodeTexImage")
    node.image=bpy.data.images.load(str(TEXTURES/("T_"+spec["base"]+".png")))
    material.node_tree.links.new(node.outputs["Color"],bsdf.inputs["Base Color"])
    return material

def remove_covered_skin(skin,bones):
    names={g.index:g.name for g in skin.vertex_groups}
    def dominant(vertex):
        best=None;weight=0.
        for group in vertex.groups:
            if group.weight>weight:best=names[group.group];weight=group.weight
        return best
    select([skin])
    bpy.ops.object.mode_set(mode="EDIT");bpy.ops.mesh.select_all(action="DESELECT");bpy.ops.object.mode_set(mode="OBJECT")
    for vertex in skin.data.vertices:vertex.select=dominant(vertex) in bones
    bpy.ops.object.mode_set(mode="EDIT");bpy.ops.mesh.delete(type="VERT");bpy.ops.object.mode_set(mode="OBJECT")

def build(identity):
    scene=reset()
    objects=import_gltf(BASE/"Base Characters/Godot - UE"/f"Superhero_{identity['sex']}_FullBody.gltf")
    rig=next(o for o in objects if o.type=="ARMATURE")
    rig.name="MaskyrRig"
    delete([o for o in objects if o.type=="MESH" and not o.data.materials])
    meshes=[o for o in alive(objects) if o.type=="MESH"]
    skin=next(o for o in meshes if "superhero" in o.name.lower())
    for m in meshes:skin_to(rig,m)
    outfit=[]
    for part in identity["parts"]:
        imported=import_gltf(OUTFITS/(plan["part_stem"](identity,part)+".gltf"))
        mesh=[o for o in imported if o.type=="MESH" and o.data.materials]
        if len(mesh)!=1:raise RuntimeError("Expected one mesh in "+part)
        skin_to(rig,mesh[0]);outfit.append(mesh[0])
        delete([o for o in imported if o not in mesh])
    if identity["hair"]:
        path=BASE/"Hairstyles/Origin at 0/FBX (Unreal Engine)"/(identity["hair"]+".fbx")
        imported=new_objects(lambda:bpy.ops.import_scene.fbx(filepath=str(path)))
        hair=[o for o in imported if o.type=="MESH"]
        delete([o for o in imported if o.type!="MESH"])
        for h in hair:
            select([h]);bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
            bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
            h.vertex_groups.new(name="Head").add(list(range(len(h.data.vertices))),1.0,"REPLACE")
            skin_to(rig,h);meshes.append(h)
    covered=plan["covered_bones"](identity)
    if covered:remove_covered_skin(skin,set(covered))
    for o in alive(meshes+outfit):
        slots=[slot_for(m) for m in o.data.materials]
        o.data.materials.clear()
        for slot in slots:o.data.materials.append(bpy.data.materials.get(slot) or make_material(slot,identity))
    groups={"Skin":[skin],"Eyes":[o for o in meshes if "eyes" in o.name.lower()],
            "Hair":[o for o in meshes if o is not skin and "eyes" not in o.name.lower()],"Outfit":outfit}
    final=[]
    for label,group in groups.items():
        group=alive(group)
        if not group:continue
        select(group)
        if len(group)>1:bpy.ops.object.join()
        joined=bpy.context.view_layer.objects.active
        joined.name=label;joined.data.name=label
        final.append(joined)
    return scene,rig,final

def export(path,objects,animated):
    select(objects)
    result=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={"ARMATURE","MESH"},
        axis_forward="-Y",axis_up="Z",apply_unit_scale=True,add_leaf_bones=False,armature_nodetype="NULL",
        bake_anim=animated,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,mesh_smooth_type="FACE")
    if "FINISHED" not in result or not path.is_file() or path.stat().st_size==0:raise RuntimeError("FBX export failed: "+path.name)

def load_actions():
    for path in UAL.values():
        imported=import_gltf(path)
        for action in bpy.data.actions:action.use_fake_user=True
        delete(imported)
    found={}
    for clip,(library,name) in plan["CLIPS"].items():
        if library=="M2M":continue
        matches=[a for a in bpy.data.actions if a.name==name]
        if len(matches)!=1:raise RuntimeError("Missing or ambiguous action: "+name)
        found[clip]=matches[0]
    return found

def bake(rig,clip,name,folder):
    """Bring one Mesh2Motion file onto the rig as an action of its own."""
    fps=bpy.context.scene.render.fps
    with tempfile.TemporaryDirectory() as work:
        plain=Path(work)/(name+".glb")
        plain.write_bytes(meshopt["unpack"]((folder/(name+".glb")).read_bytes()))
        imported=import_gltf(plain)
    source=next(o for o in imported if o.type=="ARMATURE")
    theirs=source.animation_data.action
    first,last=theirs.frame_range
    if clip=="mantle":
        times=[plan["mantle_time"](k/plan["MANTLE_FRAMES"]) for k in range(plan["MANTLE_FRAMES"]+1)]
    else:
        start,end,speed=plan["CUTS"].get(clip,(0.,None,1.))
        start=first/fps+start
        end=last/fps if end is None else first/fps+end
        count=max(1,round((end-start)/speed*fps))
        times=[start+(end-start)*k/count for k in range(count+1)]
    rig.animation_data_clear()
    poses=[]
    for k,time in enumerate(times):
        frame=time*fps
        bpy.context.scene.frame_set(int(frame),subframe=frame-int(frame))
        hips=source.matrix_world@source.pose.bones["pelvis"].head
        shift=Vector((0,0,0))
        if clip=="mantle":
            forward,up=plan["mantle_shift"](k/plan["MANTLE_FRAMES"],hips.y)
            shift=Vector((0,forward,up))
        elif clip=="land_deep":shift=Vector((0,.05-hips.y,0))
        retarget["pose"](source,rig,shift)
        poses.append({b.name:(b.matrix_basis.to_quaternion(),b.matrix_basis.to_translation()) for b in rig.pose.bones})
    delete(imported)
    animation=rig.animation_data_create()
    animation.action=bpy.data.actions.new("M2M_"+clip)
    before={}
    for k,pose in enumerate(poses):
        for bone in rig.pose.bones:
            turn,place=pose[bone.name]
            # The same turn has two quaternions: stay with the neighbour's.
            if bone.name in before and before[bone.name].dot(turn)<0:turn.negate()
            before[bone.name]=turn
            bone.rotation_mode="QUATERNION"
            bone.rotation_quaternion=turn;bone.location=place
            bone.keyframe_insert("rotation_quaternion",frame=k+1)
            bone.keyframe_insert("location",frame=k+1)
    action=animation.action
    for other in bpy.data.actions:
        if other is not action:other.use_fake_user=True
    return action

def apply(rig,action,frame):
    animation=rig.animation_data_create()
    animation.action=action
    if hasattr(action,"slots") and len(action.slots):animation.action_slot=action.slots[0]
    bpy.context.scene.frame_set(frame)

def render(scene,name):
    scene.render.engine="BLENDER_WORKBENCH"
    scene.display.shading.light="STUDIO";scene.display.shading.color_type="TEXTURE"
    scene.render.resolution_x=520;scene.render.resolution_y=780
    cam=bpy.data.objects.new("PreviewCam",bpy.data.cameras.new("PreviewCam"));scene.collection.objects.link(cam)
    cam.data.lens=60;scene.camera=cam
    for label,angle in (("front",0),("side",70)):
        a=math.radians(angle)
        # The rig faces Blender -Y; orbit around it at chest height.
        cam.location=Vector((math.sin(a)*5.2,-math.cos(a)*5.2,1.0))
        cam.rotation_euler=(Vector((0,0,.9))-cam.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath=str(preview/f"{name}-{label}.png")
        bpy.ops.render.render(write_still=True)

signature=None
count=0
for index,identity in enumerate(plan["IDENTITIES"]):
    scene,rig,meshes=build(identity)
    bones=tuple(b.name for b in rig.data.bones)
    if len(bones)!=65 or (signature and bones!=signature):raise RuntimeError("Incompatible shared rig")
    signature=bones
    for m in meshes:
        if not any(mod.type=="ARMATURE" and mod.object==rig for mod in m.modifiers):raise RuntimeError("Unskinned mesh "+m.name)
    export(output/("SK_"+identity["name"]+".fbx"),[rig,*meshes],False)
    count+=1
    if index>0 and not preview:continue
    actions=load_actions()
    if preview:
        preview.mkdir(parents=True,exist_ok=True)
        apply(rig,actions["idle"],1);render(scene,identity["name"]+"-idle")
        start,end=actions["strike"].frame_range
        apply(rig,actions["strike"],int((start+end)/2));render(scene,identity["name"]+"-strike")
    if index==0:
        clips=m2m["ensure"](SRC/"Mesh2Motion")
        for clip,(library,name) in plan["CLIPS"].items():
            if library=="M2M":
                action=bake(rig,clip,name,clips)
                start,end=action.frame_range
            else:
                action=actions[clip]
                start,end=action.frame_range
                if clip in plan["CUTS"]:start+=plan["CUTS"][clip][0]*scene.render.fps
            # A clip that leaves a bone alone must find it at rest, not as the last clip left it.
            for bone in rig.pose.bones:bone.matrix_basis.identity()
            apply(rig,action,math.ceil(start))
            scene.frame_start=math.ceil(start);scene.frame_end=math.ceil(end)
            if scene.frame_end<=scene.frame_start:raise RuntimeError("Invalid clip duration: "+clip)
            export(output/("A_"+clip+".fbx"),[rig],True)
print(f"MASKYR_RENAISSANCE_FBX_OK meshes={count} animations={len(plan['CLIPS'])}")
