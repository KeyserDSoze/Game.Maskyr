"""Bring a clip from another humanoid rig with the same bone names onto the Quaternius skeleton.

Each bone takes the source's orientation in the world and keeps its own length; only the
hips also move. `shift` moves the whole figure, frame by frame, to take out root motion.
"""
from mathutils import Matrix, Vector

# Mesh2Motion writes one bone in lower case.
NAMES={"Head":"head"}


def ordered(rig):
    """Bones with every parent before its children."""
    bones=[]
    def walk(bone):
        bones.append(bone)
        for child in bone.children:walk(child)
    for bone in rig.data.bones:
        if bone.parent is None:walk(bone)
    return bones


def pose(source,target,shift=Vector((0,0,0))):
    """Set `target` to the pose `source` shows now; both are armature objects."""
    into=target.matrix_world.inverted()
    turn=into.to_quaternion()
    done={}
    for bone in ordered(target):
        above=done.get(bone.parent.name) if bone.parent else None
        rest=bone.matrix_local
        local=bone.parent.matrix_local.inverted()@rest if bone.parent else rest
        natural=above@local if above is not None else local.copy()
        name=bone.name if bone.name in source.pose.bones else NAMES.get(bone.name,bone.name)
        posed=target.pose.bones[bone.name]
        theirs=source.pose.bones.get(name)
        if theirs is None or bone.parent is None:
            wanted=natural
        else:
            turned=turn@(source.matrix_world@theirs.matrix).to_quaternion()
            place=natural.to_translation()
            if bone.name=="pelvis":place=into@(source.matrix_world@theirs.head+shift)
            wanted=Matrix.LocRotScale(place,turned,None)
        done[bone.name]=wanted
        posed.rotation_mode="QUATERNION"
        posed.matrix_basis=natural.inverted()@wanted
    return done
