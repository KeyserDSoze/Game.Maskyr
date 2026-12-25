"""Blender background step: turn the downloaded glTF props into one light, centred FBX each (#324).

blender --background --factory-startup --python scripts/prepare-pavone-models.py -- <download dir> <output dir>

Only geometry and UVs are taken from the glTF; the editor builds the materials from the pinned
maps. Each mesh keeps its real size, sits with its bounding box centred on the origin and faces -Y.
"""
import hashlib
import json
from pathlib import Path
import runpy
import sys
import tempfile
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[1]


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def load_mesh(scene_file,geometry_file):
    """One joined mesh object from a glTF whose textures were not downloaded."""
    scene=json.loads(Path(scene_file).read_text(encoding="utf-8"))
    for key in ("images","textures","samplers"):scene.pop(key,None)
    scene["materials"]=[{"name":material.get("name","Surface")} for material in scene.get("materials",[])]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with tempfile.TemporaryDirectory() as work:
        (Path(work)/scene["buffers"][0]["uri"]).write_bytes(Path(geometry_file).read_bytes())
        (Path(work)/"scene.gltf").write_text(json.dumps(scene),encoding="utf-8")
        bpy.ops.import_scene.gltf(filepath=str(Path(work)/"scene.gltf"))
    meshes=[o for o in bpy.context.scene.objects if o.type=="MESH"]
    if not meshes:raise RuntimeError("No mesh in "+str(scene_file))
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    if len(meshes)>1:bpy.ops.object.join()
    obj=bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    return obj


def lighten(obj,triangles):
    count=sum(len(p.vertices)-2 for p in obj.data.polygons)
    if count>triangles:
        modifier=obj.modifiers.new("Lighten","DECIMATE")
        modifier.ratio=triangles/count
        modifier.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    return sum(len(p.vertices)-2 for p in obj.data.polygons)


def centre(obj):
    """Put the bounding box centre on the origin and return the size in metres."""
    points=[v.co for v in obj.data.vertices]
    low=Vector([min(p[i] for p in points) for i in range(3)])
    high=Vector([max(p[i] for p in points) for i in range(3)])
    middle=(low+high)/2
    for v in obj.data.vertices:v.co-=middle
    return [round(high[i]-low[i],4) for i in range(3)]


def build(downloads,name,entry):
    files={role:Path(downloads)/name/item["url"].rsplit("/",1)[1] for role,item in entry["files"].items()}
    obj=load_mesh(files["scene"],files["geometry"])
    triangles=lighten(obj,entry["triangles"])
    obj.name=obj.data.name=name
    return obj,centre(obj),triangles


def export(downloads,out,lock):
    out=Path(out);out.mkdir(parents=True,exist_ok=True)
    report={"version":1,"sources":{},"models":{}}
    for name,entry in lock.items():
        obj,size,triangles=build(downloads,name,entry)
        if any(abs(a-b)>.02*b+.005 for a,b in zip(size,entry["size_m"])):
            raise RuntimeError("%s measures %s, the lock says %s"%(name,size,entry["size_m"]))
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        path=out/(name+".fbx")
        result=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={"MESH"},
            axis_forward="-Y",axis_up="Z",apply_unit_scale=True,add_leaf_bones=False,mesh_smooth_type="FACE")
        if "FINISHED" not in result:raise RuntimeError("FBX export failed: "+name)
        report["models"][name]={"fbx":digest(path),"size_m":size,"triangles":triangles}
    for path in (Path(__file__),ROOT/"scripts/pavone-models.lock.json"):
        report["sources"][path.name]=digest(path)
    (out/"manifest.json").write_text(json.dumps(report,sort_keys=True,indent=1),encoding="utf-8")


if __name__=="__main__":
    downloads,out=sys.argv[sys.argv.index("--")+1:]
    models=runpy.run_path(str(ROOT/"scripts/pavone-models.py"))
    export(downloads,out,models["load"]())
