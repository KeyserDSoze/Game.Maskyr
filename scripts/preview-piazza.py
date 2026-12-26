"""Blender preview of the dressed piazza, to look at a change without the engine (#324).

blender --background --factory-startup --python scripts/preview-piazza.py -- <layout.json> <output dir> [view...]

Geometry, tones, photographs and model placements come from the same plan the editor uses;
the light and the materials are only an approximation of Unreal's. Views: square; a room use such
as DiningRoom, Bedroom or Library (the first such room of the layout); a tenement home by trade,
as Baker (its sala) or Baker:Chamber, with :1 to :3 for another corner; Stairs or Stairs:n for a
flight of steps; Front:AS and the like for a facade; Hatch:n for a trapdoor on a roof; or Tenement, that floor seen from above with its ceiling off.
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
    name,_,rest=view.partition(":")
    if name=="Front":
        # A facade from across the street, Front:AS for the south face of building A.
        building=next(b for b in data["piazza"]["buildings"] if b["id"]==rest[0])
        (x0,y0),(x1,y1)=building["min"][:2],building["max"][:2]
        middle=Vector(((x0+x1)/2,(y0+y1)/2,5.2))
        side=rest[1]
        face=Vector((middle.x,y1 if side=="N" else y0,5.2)) if side in "NS" else Vector((x1 if side=="E" else x0,middle.y,5.2))
        out=Vector((0,1 if side=="N" else -1,0)) if side in "NS" else Vector((1 if side=="E" else -1,0,0))
        along=Vector((1,0,0)) if side in "NS" else Vector((0,1,0))
        return face+out*9+along*6+Vector((0,0,-2.4)),face-along*2+Vector((0,0,.2)),22
    if name=="Hatch":
        hatches=[d for d in data["piazza"]["doors"] if d["kind"]=="hatch"]
        door=hatches[int(rest or 0)]
        middle=Vector((door["x"],door["z"],door["floor"]+door["height"]))
        nx,ny=door["normal"]
        return middle+Vector((nx*5-ny*3,ny*5+nx*3,3.6)),middle,22
    if name=="Stairs":
        # A flight seen whole from the room side, Stairs:3 for the fourth of the layout.
        flight=data["piazza"]["flights"][int(rest or 0)]
        (bx,by,low),(rx,ry,high)=flight["bottom"],flight["rim"]
        ox,oy=flight["outward"]
        middle=Vector(((bx+rx)/2,(by+ry)/2,(low+high)/2))
        return middle+Vector((-ox*7.5,-oy*7.5,.4)),middle,20
    part,_,corner=rest.partition(":")
    if part.isdigit():part,corner="",part
    rooms=data["piazza"]["rooms"]
    room=next((r for r in rooms if r.get("trade")==name and r["use"]==(part or "Dwelling")),None) or \
        next(r for r in rooms if r["use"]==name)
    (x0,y0),(x1,y1)=room["min"],room["max"]
    floor=room["height"]
    corner=int(corner or 0)
    east,north=corner%2,corner//2
    eye=Vector((x1-.3 if east else x0+.3,y1-.3 if north else y0+.3,floor+EYE+.35))
    look=Vector(((x0+x1)/2+(-.5 if east else .5),(y0+y1)/2+(-.4 if north else .4),floor+.85))
    return eye,look,16


def cutaway(data):
    """The tenement floor's bounds, and the height at which the drawing cuts it."""
    rooms=[r for r in data["piazza"]["rooms"] if r.get("trade","None")!="None"]
    floor=rooms[0]["height"]
    low=[min(r["min"][i] for r in rooms)-1 for i in (0,1)]
    high=[max(r["max"][i] for r in rooms)+1 for i in (0,1)]
    return low,high,floor,floor+2.25


def render(data,plan,models,maps,lock,view,out):
    above=view=="Tenement"
    if above:
        low,high,floor,cut=cutaway(data)
        eye=Vector(((low[0]+high[0])/2,(low[1]+high[1])/2,floor+40));look=eye-Vector((0,0,1));lens=18
    else:eye,look,lens=viewpoint(data,view)
    reach=55 if view=="square" else 45 if view.startswith("Front") else 14
    def near(center,size):
        if above:
            return all(low[i]-size[i]/2<center[i]<high[i]+size[i]/2 for i in (0,1)) and floor-.3<center[2]<cut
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
        center,size=list(box["center"]),list(box["size"])
        if above:
            bottom,top=center[2]-size[2]/2,min(center[2]+size[2]/2,cut)
            if top<=bottom:continue
            center[2],size[2]=(bottom+top)/2,top-bottom
        if tone and near(center,size):place(mesh("Cube",tone),center,size)
    for part in plan["parts"]:
        if near(part["center"],part["size"]):
            place(mesh(part["shape"],part["tone"]),part["center"],part["size"],part["rotation"])
    for q in plan["models"]:
        if near(q["center"],q["size"]):
            data_,size=models[q["model"]]
            place(data_,q["center"],[q["size"][i]/size[i] for i in range(3)],q["rotation"])
    # The leaves are drawn by the game: here as a match begins, shops and guarded portals open.
    for door in data["piazza"].get("doors",[]):
        nx,ny=door["normal"];tx,ty=-ny,nx
        if door["kind"]=="hatch":
            x,y,top=door["x"],door["z"],door["floor"]+door["height"]
            long,deep=door["width"],door["depth"]
            size=(deep,long) if nx else (long,deep)
            if near((x,y,top),(*size,0)):
                place(mesh("Cube","Walnut"),(x,y,top-.03),(size[0]-.02,size[1]-.02,.08))
                for at in (-.38,0,.38):
                    place(mesh("Cube","Iron"),(x+tx*long*at,y+ty*long*at,top+.02),(deep-.1,.1,.03) if nx else (.1,deep-.1,.03))
            continue
        half,home=door["width"]/2-.03,door["kind"]=="home"
        angle=1.66 if door["kind"] in ("shop","guarded") else 0
        for side in (1,) if home else (-1,1):
            length=half*2 if home else half
            dx=-tx*side*math.cos(angle)-nx*math.sin(angle);dy=-ty*side*math.cos(angle)-ny*math.sin(angle)
            x,y=door["x"]+tx*side*half+dx*length/2,door["z"]+ty*side*half+dy*length/2
            turn=(0,math.degrees(math.atan2(dy,dx)),0)
            if not near((x,y,door["floor"]),(length,length,0)):continue
            place(mesh("Cube","Walnut"),(x,y,door["floor"]+door["height"]/2),(length-.01,.08,door["height"]-.04),turn)
            for at in (.14,.5,.86):
                place(mesh("Cube","Iron"),(x,y,door["floor"]+door["height"]*at),(length-.1,.1,.08),turn)
    scene=bpy.context.scene
    for light in plan["lights"]:
        if (above and near(light["position"][:2]+[floor],(0,0,0))) or \
           (not above and view!="square" and (Vector(light["position"])-eye).length<18):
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
    if above:
        camera.type="ORTHO";camera.ortho_scale=high[0]-low[0];obj.rotation_euler=(0,0,0)
    scene.collection.objects.link(obj);scene.camera=obj
    scene.render.engine="CYCLES";scene.cycles.samples=48;scene.cycles.use_denoising=True
    scene.render.resolution_x,scene.render.resolution_y=1280,720
    if above:scene.render.resolution_x,scene.render.resolution_y=2000,int(2000*(high[1]-low[1])/(high[0]-low[0]))
    scene.view_settings.view_transform="AgX"
    scene.view_settings.exposure=0 if view=="square" or above else .8
    scene.render.filepath=str(out/(view.replace(":","-")+".png"))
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
