"""Run the Unreal dressing script against a stand-in editor and check its evidence.

This cannot prove the Unreal API calls, but it executes every planner, material,
batch and light path of dress_vertical.py, which otherwise only runs in the editor,
and then the launcher's own PowerShell gates on the report.
"""
import hashlib
import json
import os
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
import tempfile
import types
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=Path(os.environ.get("MASKYR_EXPORTED_DISTRICT") or ROOT/"scripts/fixtures/district-v3.json")

class AnyType(type):
    def __instancecheck__(cls,instance):return isinstance(instance,Fake)
    def __getattr__(cls,name):return Fake(name)

class Fake(metaclass=AnyType):
    """An object that accepts any editor call and remembers its properties."""
    def __init__(self,*args,**values):
        self.__dict__.update(values)
        self.__dict__.setdefault("props",{})
    def __getattr__(self,name):
        if name.startswith("__"):raise AttributeError(name)
        return self.__dict__.setdefault(name,Fake(name))
    def __call__(self,*args,**values):return Fake()
    def __hash__(self):return id(self)
    def set_editor_property(self,name,value):self.props[name]=value
    def get_editor_property(self,name):
        if name not in self.props:self.props[name]=Fake(name)
        return self.props[name]

class Vector:
    def __init__(self,x=0.,y=0.,z=0.):self.x,self.y,self.z=x,y,z

class Actor(Fake):
    def __init__(self,kind,label="",collides=False,bounds=None):
        super().__init__(kind=kind,label=label,collides=collides,bounds=bounds,component=Component())
    def set_actor_label(self,label):self.label=label
    def get_actor_label(self):return self.label
    def set_actor_enable_collision(self,value):self.collides=value
    def get_actor_enable_collision(self):return self.collides
    def get_actor_bounds(self,only_colliding):return self.bounds
    def get_component_by_class(self,cls):return self.component
    def get_editor_property(self,name):
        return self.component if name=="static_mesh_component" else super().get_editor_property(name)

class Component(Fake):
    def get_collision_enabled(self):return "none"

def editor(data):
    """A minimal `unreal` module holding the generated canonical actors."""
    module=types.ModuleType("unreal")
    actors=[Actor("StaticMeshActor",f"Maskyr_Vertical_Box_{i}",True,
        (Vector(*(v*100 for v in b["center"])),Vector(*(v*50 for v in b["size"]))))
        for i,b in enumerate(data["boxes"])]
    spawned=[]
    class Subsystem(Fake):
        def load_level(self,path):return True
        def save_current_level(self):return True
        def get_all_level_actors(self):return list(actors)
        def spawn_actor_from_class(self,cls,location,rotation=None):
            actor=Actor(getattr(cls,"__name__","actor"));actor.location=location;actor.rotation=rotation
            spawned.append(actor);return actor
        def destroy_actor(self,actor):return True
        def save_loaded_asset(self,asset,only_if_is_dirty=True):return True
        def does_asset_exist(self,path):return False
    subsystem=Subsystem()
    fixed={
        "get_editor_subsystem":lambda cls:subsystem,
        "load_asset":lambda path:Fake(path=path),
        "Vector":Vector,
        "Color":lambda **values:Fake(**values),
        "log":lambda message:None,
        "log_warning":lambda message:None,
        "CollisionEnabled":types.SimpleNamespace(NO_COLLISION="none"),
    }
    module.__dict__.update(fixed)
    # Every other engine name is a permissive class, so isinstance checks work.
    module.__getattr__=lambda name:module.__dict__.setdefault(name,AnyType(name,(Fake,),{}))
    module.spawned=spawned
    return module

class DressingRunTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        raw=LAYOUT.read_bytes();cls.data=json.loads(raw)
        cls.unreal=editor(cls.data)
        real=runpy.run_path
        def run_path(path,*args,**values):
            # Mesh import needs Blender output; the dressing only needs the mesh names.
            if str(path).endswith("import_district_meshes.py"):
                names=("FountainStone","FountainTrim","CanvasPrimary","CanvasSecondary",
                       "WindowFoliage","WindowFlowers","ArchGlass","ArchStone")
                sources={n:hashlib.sha256((ROOT/n).read_bytes()).hexdigest()
                    for n in ("scripts/district-meshes.py","scripts/export-district-meshes.py")}
                return {"ensure":lambda folder,root:({n:Fake(name=n) for n in names},{"sources":sources})}
            return real(path,*args,**values)
        with tempfile.TemporaryDirectory() as work:
            evidence=Path(work)/"geometry.json";result=Path(work)/"dressing.json"
            evidence.write_text(json.dumps({"layoutSha256":hashlib.sha256(raw).hexdigest(),
                "boxes":len(cls.data["boxes"]),"links":len(cls.data["links"])}))
            values={"MASKYR_VERTICAL_LAYOUT":str(LAYOUT),"MASKYR_VERTICAL_REPORT":str(evidence),
                    "MASKYR_DRESS_REPORT":str(result),"MASKYR_DISTRICT_MESHES":work}
            saved={k:os.environ.get(k) for k in (*values,"MASKYR_RENAISSANCE_KIT","MASKYR_DISTRICT_CC0_MANIFEST")}
            previous=sys.modules.get("unreal")
            try:
                os.environ.update(values)
                for key in ("MASKYR_RENAISSANCE_KIT","MASKYR_DISTRICT_CC0_MANIFEST"):os.environ.pop(key,None)
                sys.modules["unreal"]=cls.unreal;runpy.run_path=run_path
                real(str(ROOT/"src/unreal/Editor/dress_vertical.py"))
                cls.report=json.loads(result.read_text())
            finally:
                runpy.run_path=real
                if previous is None:sys.modules.pop("unreal",None)
                else:sys.modules["unreal"]=previous
                for key,value in saved.items():
                    if value is None:os.environ.pop(key,None)
                    else:os.environ[key]=value

    def test_evidence_matches_the_current_planners(self):
        validator=runpy.run_path(str(ROOT/"scripts/validate-district-interior-evidence.py"))
        validator["validate"](self.data,self.report)
        batches=runpy.run_path(str(ROOT/"scripts/district-batches.py"))
        batches["validate_report"](self.data,self.report)

    def test_every_planned_light_is_spawned_with_a_draw_distance(self):
        lighting=runpy.run_path(str(ROOT/"scripts/district-lighting.py"))
        lights=[a for a in self.unreal.spawned if a.label.startswith(
            ("Maskyr_City_Light_","Maskyr_City_WindowLight_","Maskyr_City_StreetLight_"))]
        self.assertEqual(len(lights),sum(self.report[k] for k in ("interiorLights","windowLights","streetLights")))
        self.assertEqual(len(lights),len({a.label for a in lights}))
        for light in lights:
            settings=light.component.props
            self.assertGreater(settings["intensity"],0)
            self.assertEqual(settings["max_draw_distance"],lighting["DRAW_DISTANCE"])

    # The launcher dresses the exported residential district, never the baseline fixture.
    @unittest.skipUnless(shutil.which("pwsh") and os.environ.get("MASKYR_EXPORTED_DISTRICT"),
        "needs PowerShell and MASKYR_EXPORTED_DISTRICT")
    def test_launcher_gates_accept_the_evidence(self):
        lines=(ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8-sig").splitlines()
        def find(start,text):return next(i for i in range(start,len(lines)) if text in lines[i])
        start=find(find(0,"src/unreal/Editor/dress_vertical.py"),"$e=Get-Content $result -Raw")
        end=find(start,"throw 'Invalid piazza dressing evidence'")+1
        with tempfile.TemporaryDirectory() as work:
            result=Path(work)/"dressing.json";result.write_text(json.dumps(self.report))
            script=Path(work)/"gates.ps1"
            script.write_text("\n".join(["$ErrorActionPreference='Stop'",f"$root='{ROOT}'",
                f"$layout='{LAYOUT.resolve()}'",f"$result='{result}'",*lines[start:end+1]]))
            env=dict(os.environ,PYTHONDONTWRITEBYTECODE="1",HOME=os.environ.get("HOME") or work)
            env.pop("MASKYR_RENAISSANCE_KIT",None)
            if not shutil.which("python"):
                (Path(work)/"python").symlink_to(sys.executable)
                env["PATH"]=work+os.pathsep+env["PATH"]
            run=subprocess.run(["pwsh","-NoProfile","-File",str(script)],
                env=env,capture_output=True,text=True,timeout=300)
        self.assertEqual(run.returncode,0,run.stdout+run.stderr)

if __name__=="__main__":unittest.main()
