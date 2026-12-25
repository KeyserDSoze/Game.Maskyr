"""Blender preview of the dressed piazza, to look at a change without the engine (#324).

blender --background --factory-startup --python scripts/preview-piazza.py -- <layout.json> <output dir> [view...]

Geometry, tones, photographs and model placements come from the same plan the editor uses;
the light and the materials are only an approximation of Unreal's. Views: square, or a room use
such as DiningRoom, Bedroom or Library (the first such room of the layout).
"""
import json
import math
from pathlib import Path
import runpy
import sys
import tempfile
import bpy
from mathutils import Vector

ROOT=Path(__file__).resolve().parents[1]
DRESS=runpy.run_path(str(ROOT/"scripts/pavone-dressing.py"))
MODELS=runpy.run_path(str(ROOT/"scripts/pavone-models.py"))
SURFACES=runpy.run_path(str(ROOT/"scripts/pavone-surfaces.py"))
PREPARE=runpy.run_path(str(ROOT/"scripts/prepare-pavone-models.py"),run_name="preview")
EYE=1.65


def image_node(material,path,colour=True):
    node=material.node_tree.nodes.new("ShaderNodeTexImage")
    node.image=bpy.data.images.load(str(Path(path).resolve()),check_existing=True)
    if not colour:node.image.colorspace_settings.name="Non-Color"
    return node


def tone_material(name,plan,maps,lock):
    family,colour,roughness,metallic=plan["tones"][name]
    material=bpy.data.materials.new(name);material.use_nodes=True
    nodes,links=material.node_tree.nodes,material.node_tree.links
    shader=nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value=roughness
    shader.inputs["Metallic"].default_value=metallic
    shader.inputs["Base Color"].default_value=(*colour,1)
    if family in maps:
        period,share=SURFACES["FAMILIES"][family]
        position=nodes.new("ShaderNodeNewGeometry")
        scale=nodes.new("ShaderNodeVectorMath");scale.operation="SCALE"
        scale.inputs["Scale"].default_value=100/period
        links.new(position.outputs["Position"],scale.inputs[0])
        texture=image_node(material,maps[family]["Color"])
        texture.projection="BOX"
        links.new(scale.outputs[0],texture.inputs["Vector"])
        tint=nodes.new("ShaderNodeVectorMath");tint.operation="MULTIPLY"
        tint.inputs[1].default_value=[colour[i]*share/max(lock[family]["mean_linear"][i],.004) for i in range(3)]
        links.new(texture.outputs["Color"],tint.inputs[0])
        links.new(tint.outputs[0],shader.inputs["Base Color"])
    elif family in ("Flame","Lantern","Daylight"):
        shader.inputs["Emission Color"].default_value=(*colour,1)
        shader.inputs["Emission Strength"].default_value=4 if family=="Flame" else 1.5
    return material


def primitive(shape):
    if shape=="Cube":bpy.ops.mesh.primitive_cube_add(size=1)
    elif shape=="Cylinder":bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=.5,depth=1)
    elif shape=="Sphere":bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,radius=.5)
    else:bpy.ops.mesh.primitive_cone_add(vertices=20,radius1=.5,depth=1)
    obj=bpy.context.object
    mesh=obj.data
    bpy.data.objects.remove(obj)
    return mesh


def place(mesh,center,scale,rotation=(0,0,0)):
    obj=bpy.data.objects.new("part",mesh)
    obj.location=center;obj.scale=scale
    pitch,yaw,roll=map(math.radians,rotation)
    # Unreal's (pitch, yaw, roll) in the layout's own coordinates.
    obj.rotation_euler=(-roll,-pitch,yaw)
    bpy.context.scene.collection.objects.link(obj)


def build_models(downloads,prepared,lock):
    """The exported meshes, mirrored in Y the way Unreal imports them, with their colour maps."""
    result={}
    for name,entry in lock.items():
        before=set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(prepared/(name+".fbx")))
        obj=(set(bpy.data.objects)-before).pop()
        world=obj.matrix_world.copy()
        mesh=obj.data
        mesh.transform(world)
        for vertex in mesh.vertices:vertex.co.y=-vertex.co.y
        mesh.flip_normals()
        material=bpy.data.materials.new(name);material.use_nodes=True
        links=material.node_tree.links;shader=material.node_tree.nodes["Principled BSDF"]
        links.new(image_node(material,MODELS["target"](downloads,name,entry["files"]["Color"])).outputs["Color"],
            shader.inputs["Base Color"])
        surface=material.node_tree.nodes.new("ShaderNodeSeparateColor")
        links.new(image_node(material,MODELS["target"](downloads,name,entry["files"]["Surface"]),False).outputs["Color"],
            surface.inputs["Color"])
        links.new(surface.outputs["Green"],shader.inputs["Roughness"])
        if entry["packed"]:links.new(surface.outputs["Blue"],shader.inputs["Metallic"])
        mesh.materials.clear();mesh.materials.append(material)
        size=[max(v.co[i] for v in mesh.vertices)-min(v.co[i] for v in mesh.vertices) for i in range(3)]
        bpy.data.objects.remove(obj)
        result[name]=(mesh,size)
    return result


def viewpoint(data,view):
    """Where to stand and what to look at."""
    if view=="square":
        (x0,y0),(x1,y1)=(-22.,-14.),(2.,4.)
        return Vector((x0,y0,EYE)),Vector((x1,y1,2.2)),24
    room=next(r for r in data["piazza"]["rooms"] if r["use"]==view)
    (x0,y0),(x1,y1)=room["min"],room["max"]
    floor=room["height"]
    return Vector((x0+.45,y0+.45,floor+EYE+.2)),Vector(((x0+x1)/2+.6,(y0+y1)/2+.6,floor+.7)),18


def render(data,plan,models,maps,lock,view,out):
    eye,look,lens=viewpoint(data,view)
    reach=55 if view=="square" else 14
    def near(center,size):
        return (Vector(center[:2])-eye.xy).length-max(size[:2])/2<reach
    materials={}
    def material(tone):
        if tone not in materials:materials[tone]=tone_material(tone,plan,maps,lock)
        return materials[tone]
    meshes={}
    def mesh(shape,tone):
        if (shape,tone) not in meshes:
            data_=primitive(shape);data_.materials.clear();data_.materials.append(material(tone))
            meshes[(shape,tone)]=data_
        return meshes[(shape,tone)]
    for box,tone in zip(data["boxes"],plan["boxes"]):
        if tone and near(box["center"],box["size"]):place(mesh("Cube",tone),box["center"],box["size"])
    for part in plan["parts"]:
        if near(part["center"],part["size"]):
            place(mesh(part["shape"],part["tone"]),part["center"],part["size"],part["rotation"])
    for q in plan["models"]:
        if near(q["center"],q["size"]):
            data_,size=models[q["model"]]
            place(data_,q["center"],[q["size"][i]/size[i] for i in range(3)],q["rotation"])
    scene=bpy.context.scene
    for light in plan["lights"]:
        if (Vector(light["position"])-eye).length<18 and view!="square":
            lamp=bpy.data.lights.new("lamp","POINT")
            lamp.energy=light["lumens"]/12;lamp.color=[c/255 for c in light["color"]];lamp.shadow_soft_size=.1
            obj=bpy.data.objects.new("lamp",lamp);obj.location=light["position"];scene.collection.objects.link(obj)
    world=bpy.data.worlds.new("sky");scene.world=world;world.use_nodes=True
    background=world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value=(.42,.55,.78,1);background.inputs["Strength"].default_value=.9
    sun=bpy.data.lights.new("sun","SUN");sun.energy=3.5;sun.color=(1,.9,.75);sun.angle=math.radians(1)
    obj=bpy.data.objects.new("sun",sun);obj.rotation_euler=(math.radians(52),0,math.radians(-35))
    scene.collection.objects.link(obj)
    camera=bpy.data.cameras.new("camera");camera.lens=lens;camera.sensor_width=36
    obj=bpy.data.objects.new("camera",camera);obj.location=eye
    obj.rotation_euler=(look-eye).to_track_quat("-Z","Y").to_euler()
    scene.collection.objects.link(obj);scene.camera=obj
    scene.render.engine="CYCLES";scene.cycles.samples=48;scene.cycles.use_denoising=True
    scene.render.resolution_x,scene.render.resolution_y=1280,720
    scene.view_settings.view_transform="AgX"
    scene.view_settings.exposure=0 if view=="square" else .8
    scene.render.filepath=str(out/(view+".png"))
    bpy.ops.render.render(write_still=True)


def main():
    layout,out,*views=sys.argv[sys.argv.index("--")+1:]
    data=json.loads(Path(layout).read_text(encoding="utf-8"))
    out=Path(out).resolve();out.mkdir(parents=True,exist_ok=True)
    model_lock=MODELS["load"]();surface_lock=SURFACES["load"]()
    MODELS["fetch"]();SURFACES["fetch"]()
    maps=SURFACES["available"]()
    plan=DRESS["plan"](data,{name:entry["size_m"] for name,entry in model_lock.items()})
    with tempfile.TemporaryDirectory() as work:
        prepared=Path(work)
        PREPARE["export"](MODELS["DIRECTORY"],prepared,model_lock)
        for view in views or ["square","DiningRoom","Bedroom"]:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            models=build_models(MODELS["DIRECTORY"],prepared,model_lock)
            render(data,plan,models,maps,surface_lock,view,out)


if __name__=="__main__":main()
