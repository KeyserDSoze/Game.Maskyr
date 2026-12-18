"""Blender background exporter for original district static meshes."""
import hashlib
import json
from pathlib import Path
import runpy
import sys
import bpy

root=Path(__file__).resolve().parents[1]
out=Path(sys.argv[sys.argv.index("--")+1]).resolve()
out.mkdir(parents=True,exist_ok=True)
source=root/"scripts/district-meshes.py"
meshes=runpy.run_path(str(source))["build"]()
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

bpy.context.scene.unit_settings.system="METRIC"
bpy.context.scene.unit_settings.scale_length=1
for name,data in meshes.items():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(data["vertices"],[],data["faces"])
    mesh.update()
    if mesh.validate(verbose=True):raise RuntimeError("Invalid generated mesh: "+name)
    uv=mesh.uv_layers.new(name="UVMap")
    for poly,smooth in zip(mesh.polygons,data["smooth"]):
        poly.use_smooth=smooth
        # Planar UVs at a two-metre repeat, with a projection chosen per face.
        axis=max(range(3),key=lambda i:abs(poly.normal[i]))
        for li in poly.loop_indices:
            p=mesh.vertices[mesh.loops[li].vertex_index].co
            u,v=(p.y,p.z) if axis==0 else (p.x,p.z) if axis==1 else (p.x,p.y)
            uv.data[li].uv=(u/2,v/2)
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    result=bpy.ops.export_scene.fbx(filepath=str(out/(name+".fbx")),use_selection=True,
        object_types={"MESH"},axis_forward="-Y",axis_up="Z",apply_unit_scale=True,
        add_leaf_bones=False,mesh_smooth_type="FACE")
    if "FINISHED" not in result:raise RuntimeError("FBX export failed: "+name)
manifest={"version":1,"sources":{str(p.relative_to(root)).replace("\\","/"):digest(p)
    for p in (source,Path(__file__).resolve())},
    "files":{name:digest(out/(name+".fbx")) for name in meshes}}
(out/"manifest.json").write_text(json.dumps(manifest,sort_keys=True),encoding="utf-8")
