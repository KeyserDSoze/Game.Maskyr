"""The piazza's photographic surfaces (#323): the pinned download, and the editor script that uses them.

The editor script runs against a stand-in `unreal` module that records the material graphs.
This cannot prove the engine calls or compile the HLSL, but it executes both the photographic
and the plain path and checks that every material input is connected.
MASKYR_PIAZZA_LAYOUT points at the export; without it the test makes one with the harness.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import subprocess
import sys
import tempfile
import types
import unittest

ROOT=Path(__file__).resolve().parents[1]
SURFACES=runpy.run_path(str(ROOT/"scripts/pavone-surfaces.py"))
STAND_IN=runpy.run_path(str(ROOT/"scripts/test-dress-vertical-run.py"))
Fake=STAND_IN["Fake"]
FAMILIES={"Plaster","Masonry","Paving","Roofing","Cotto","Wood"}
CHANNELS=("Color","Normal","Roughness")


def small_lock():
    """A lock whose downloads are a few bytes, so no network or real maps are needed."""
    return {family:{"asset":family.lower(),"maps":{channel:{"url":"https://example.invalid/%s%s.jpg"%(family,channel),
        "sha256":hashlib.sha256((family+channel).encode()).hexdigest()} for channel in CHANNELS},
        "mean_linear":[.2,.2,.2]} for family in FAMILIES}


def serve(url):
    return url.rsplit("/",1)[1][:-4].encode()


class DownloadTests(unittest.TestCase):
    def test_every_family_is_pinned_to_three_cc0_maps(self):
        lock=SURFACES["load"]()
        self.assertEqual(set(lock),FAMILIES)
        self.assertEqual(set(SURFACES["FAMILIES"]),FAMILIES)
        for family,entry in lock.items():
            self.assertEqual(entry["license"],"CC0-1.0",family)
            self.assertEqual(set(entry["maps"]),set(CHANNELS),family)
            for item in entry["maps"].values():
                self.assertTrue(item["url"].startswith("https://dl.polyhaven.org/"),item["url"])
                self.assertRegex(item["sha256"],r"^[0-9a-f]{64}$")
            self.assertTrue(all(0<v<1 for v in entry["mean_linear"]),family)

    def test_a_download_is_verified_and_done_once(self):
        lock=small_lock();asked=[]
        def get(url):asked.append(url);return serve(url)
        with tempfile.TemporaryDirectory() as work:
            directory=Path(work)/"surfaces"
            self.assertEqual(SURFACES["available"](lock,directory),{})
            SURFACES["fetch"](lock,directory,get)
            SURFACES["fetch"](lock,directory,get)
            self.assertEqual(len(asked),len(FAMILIES)*3)
            found=SURFACES["available"](lock,directory)
            self.assertEqual(set(found),FAMILIES)
            self.assertEqual(found["Wood"]["Color"].read_bytes(),b"WoodColor")

    def test_a_wrong_or_missing_map_leaves_the_plain_surfaces(self):
        lock=small_lock()
        with tempfile.TemporaryDirectory() as work:
            directory=Path(work)
            with self.assertRaises(ValueError):SURFACES["fetch"](lock,directory,lambda url:b"tampered")
            self.assertEqual(list(directory.iterdir()),[],"a refused download must not stay")
            SURFACES["fetch"](lock,directory,serve)
            SURFACES["available"](lock,directory)["Paving"]["Normal"].write_bytes(b"broken")
            self.assertEqual(SURFACES["available"](lock,directory),{},"all the maps or none")


def layout():
    path=os.environ.get("MASKYR_PIAZZA_LAYOUT")
    if path:return Path(path)
    path=Path(tempfile.mkdtemp())/"piazza.json"
    subprocess.run(["dotnet","run","--project",str(ROOT/"src/tools/MatchHarness"),"-c","Release","--",
                    "--vertical-layout-piazza",str(path)],check=True,capture_output=True)
    return path


MODEL_LOCK=json.loads((ROOT/"scripts/pavone-models.lock.json").read_text(encoding="utf-8"))


class Instances(Fake):
    """A dressing batch that knows how many instances it was given."""
    def get_instance_count(self):return self.props["count"]


def editor(data):
    """The stand-in editor, recording material graphs and instance parents."""
    module=STAND_IN["editor"](data)
    record=type("Record",(),{})()
    record.expressions,record.links,record.outputs,record.parents,record.materials=[],[],[],{},[]
    record.batches,record.lods,record.warnings=[],{},[]
    class Expression(Fake):pass
    class Library:
        @staticmethod
        def create_material_expression(material,cls,x,y):
            node=Expression(kind=cls.__name__,material=material);record.expressions.append(node);return node
        @staticmethod
        def connect_material_expressions(a,out,b,into):record.links.append((a,b,into));return True
        @staticmethod
        def connect_material_property(node,out,prop):record.outputs.append((node.material,prop));return True
        @staticmethod
        def recompile_material(material):pass
        @staticmethod
        def get_statistics(material):pass
        @staticmethod
        def set_material_instance_parent(instance,parent):record.parents[instance.path]=parent
        @staticmethod
        def set_material_instance_scalar_parameter_value(*args):return True
        @staticmethod
        def set_material_instance_vector_parameter_value(*args):return True
        @staticmethod
        def set_material_instance_texture_parameter_value(*args):return True
    class Tools:
        @staticmethod
        def create_asset(name,folder,cls,factory):
            asset=Fake(path=name)
            if cls.__name__=="Material":record.materials.append(asset)
            return asset
        @staticmethod
        def import_asset_tasks(tasks):pass
    spawn=module.get_editor_subsystem(None).spawn_actor_from_class
    def spawn_with_batches(cls,location,rotation=None):
        actor=spawn(cls,location,rotation)
        def configure(mesh,material,transforms,shadow):
            actor.component=Instances(props={"count":len(transforms)})
            record.batches.append((mesh,material,transforms))
        actor.configure=configure
        return actor
    module.get_editor_subsystem(None).spawn_actor_from_class=spawn_with_batches
    subsystem=module.get_editor_subsystem
    # As under -run=pythonscript: the mesh editor's module loads after the editor made its subsystems,
    # so there is no instance to give (#352).
    module.get_editor_subsystem=lambda cls:None if getattr(cls,"__name__","")=="StaticMeshEditorSubsystem" else subsystem(cls)
    class MeshEditor:
        def set_lods(self,mesh,options):
            record.lods[mesh.path]=options.props["reduction_settings"]
            return len(record.lods[mesh.path])
    module.new_object=lambda cls:MeshEditor()
    module.log_warning=record.warnings.append
    load=module.load_asset
    def load_asset(path):
        asset=load(path)
        name=path.rsplit("/",1)[1]
        if name.startswith("SM_Prop"):
            # An imported prop: centred, at the real size in centimetres.
            half=[metres*50 for metres in MODEL_LOCK[name.split("_",2)[2]]["size_m"]]
            box=Fake(props={"min":STAND_IN["Vector"](*(-v for v in half)),"max":STAND_IN["Vector"](*half)})
            asset.get_bounding_box=lambda:box
        return asset
    module.load_asset=load_asset
    module.MaterialProperty=types.SimpleNamespace(**{name:name for name in
        ("MP_BASE_COLOR","MP_ROUGHNESS","MP_NORMAL","MP_METALLIC","MP_EMISSIVE_COLOR","MP_SPECULAR",
         "MP_OPACITY","MP_REFRACTION","MP_WORLD_POSITION_OFFSET","MP_AMBIENT_OCCLUSION")})
    module.MaterialEditingLibrary=Library
    module.AssetToolsHelpers=Fake(get_asset_tools=lambda:Tools)
    module.record=record
    return module


def dress(path,surfaces,ready={},change=None):
    """Run dress_piazza.py with these photographic maps and prepared 3D models ({} for none).

    change(unreal) may alter the stand-in editor first."""
    raw=path.read_bytes();data=json.loads(raw)
    unreal=editor(data)
    if change:change(unreal)
    real=runpy.run_path
    def run_path(script,*args,**values):
        loaded=real(script,*args,**values)
        if str(script).endswith("pavone-surfaces.py"):loaded["available"]=lambda *ignored:surfaces
        if str(script).endswith("pavone-models.py"):loaded["prepared"]=lambda *ignored:ready
        return loaded
    with tempfile.TemporaryDirectory() as work:
        evidence=Path(work)/"geometry.json";result=Path(work)/"dressing.json"
        evidence.write_text(json.dumps({"layoutSha256":hashlib.sha256(raw).hexdigest(),
            "boxes":len(data["boxes"]),"links":len(data["links"])}))
        values={"MASKYR_VERTICAL_LAYOUT":str(path),"MASKYR_VERTICAL_REPORT":str(evidence),"MASKYR_DRESS_REPORT":str(result)}
        if ready:values["MASKYR_PIAZZA_MODEL_DIR"]=work
        optional=("MASKYR_DISTRICT_CC0_MANIFEST","MASKYR_PIAZZA_SURFACES","MASKYR_PIAZZA_MODELS","MASKYR_PIAZZA_MODEL_DIR")
        saved={k:os.environ.get(k) for k in {*values,*optional}}
        previous=sys.modules.get("unreal")
        try:
            for key in optional:os.environ.pop(key,None)
            os.environ.update(values)
            sys.modules["unreal"]=unreal;runpy.run_path=run_path
            real(str(ROOT/"src/unreal/Editor/dress_piazza.py"))
            return unreal.record,json.loads(result.read_text())
        finally:
            runpy.run_path=real
            if previous is None:sys.modules.pop("unreal",None)
            else:sys.modules["unreal"]=previous
            for key,value in saved.items():
                if value is None:os.environ.pop(key,None)
                else:os.environ[key]=value


class EditorRunTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path=layout()
        maps={family:{channel:Path(family+channel+".jpg") for channel in CHANNELS} for family in FAMILIES}
        cls.photo,cls.photo_report=dress(path,maps)
        cls.plain,cls.plain_report=dress(path,{})

    def photographic(self):
        return [m for m in self.photo.materials if m.path.startswith("M_Photo")]

    def parent_of(self,record,tone):
        found={record.parents[path].path for path in record.parents if path.startswith("MI_Pavone_"+tone+"_")}
        self.assertEqual(len(found),1,(tone,found))
        return found.pop()

    def test_each_family_gets_a_photographic_material(self):
        self.assertEqual({m.path.rsplit("_",1)[1] for m in self.photographic()},FAMILIES)
        for tone,family in (("Walnut","Wood"),("Oak","Wood"),("Cobble","Paving"),("WallA","Masonry"),
                            ("WallB","Plaster"),("Cotto","Cotto"),("RoofTrim","Roofing")):
            self.assertRegex(self.parent_of(self.photo,tone),r"^M_Photo[0-9a-f]+_%s$"%family)
        self.assertEqual(self.photo_report["surfaces"],"photographic")

    def test_every_input_of_the_photographic_materials_is_connected(self):
        for material in self.photographic():
            self.assertIs(material.props["tangent_space_normal"],False,"normals are built in world space")
            self.assertEqual({p for m,p in self.photo.outputs if m is material},
                {"MP_BASE_COLOR","MP_ROUGHNESS","MP_NORMAL","MP_METALLIC"})
            nodes=[n for n in self.photo.expressions if n.material is material]
            custom=[n for n in nodes if n.kind=="MaterialExpressionCustom"]
            self.assertGreaterEqual(len(custom),4)
            for node in custom:
                declared={i.props["input_name"] for i in node.props["inputs"]}
                self.assertEqual({into for a,b,into in self.photo.links if b is node},declared,node.props["description"])
                for name in declared:self.assertRegex(node.props["code"],r"\b%s\b"%name)
            for node in nodes:
                if node.kind=="MaterialExpressionTextureSample":
                    self.assertTrue(any(b is node and into=="Coordinates" for a,b,into in self.photo.links))

    def test_without_the_download_the_plain_surfaces_are_used(self):
        self.assertFalse([m for m in self.plain.materials if m.path.startswith("M_Photo")])
        self.assertEqual(self.plain_report["surfaces"],"baseline")
        self.assertEqual(self.parent_of(self.plain,"Walnut"),"/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy")
        self.assertEqual(self.plain_report["parts"],self.photo_report["parts"])

    def test_the_launcher_downloads_before_dressing(self):
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8-sig")
        self.assertLess(launcher.index("scripts/pavone-surfaces.py"),launcher.index("src/unreal/Editor/dress_piazza.py"))
        self.assertIn("M_(Photo|Prop).*Failed to compile",launcher)


if __name__=="__main__":unittest.main()
