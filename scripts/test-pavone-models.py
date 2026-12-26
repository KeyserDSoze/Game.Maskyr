"""The piazza's 3D models (#324): the pinned download, where each model goes, and the editor script.

No engine or Blender needed: the editor script runs against the stand-in of
test-pavone-surfaces.py. MASKYR_PIAZZA_LAYOUT points at the export; without it the test makes one.
"""
import hashlib
import json
import math
from pathlib import Path
import runpy
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
MODELS=runpy.run_path(str(ROOT/"scripts/pavone-models.py"))
DRESS=runpy.run_path(str(ROOT/"scripts/pavone-dressing.py"))
STAGE=runpy.run_path(str(ROOT/"scripts/test-pavone-surfaces.py"))
LOCK=MODELS["load"]()
SIZES={name:entry["size_m"] for name,entry in LOCK.items()}
ROLES={"scene","geometry","Color","Normal","Surface"}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def across_and_deep(size,turn):
    """A placement's extent along the piece's own width and depth."""
    return (size[1],size[0]) if turn else (size[0],size[1])


def world_bounds(part):
    yaw=math.radians(part["rotation"][1]);x,y,z=part["size"]
    half=((abs(math.cos(yaw))*x+abs(math.sin(yaw))*y)/2,(abs(math.sin(yaw))*x+abs(math.cos(yaw))*y)/2,z/2)
    return [(part["center"][i]-half[i],part["center"][i]+half[i]) for i in range(3)]


class DownloadTests(unittest.TestCase):
    def test_every_model_a_rule_uses_is_pinned_and_cc0(self):
        self.assertEqual({name for rule in MODELS["RULES"].values() for name in rule["models"]},set(LOCK))
        for name,entry in LOCK.items():
            self.assertEqual(entry["license"],"CC0-1.0",name)
            self.assertEqual(set(entry["files"]),ROLES,name)
            for item in entry["files"].values():
                self.assertTrue(item["url"].startswith("https://dl.polyhaven.org/"),item["url"])
                self.assertRegex(item["sha256"],r"^[0-9a-f]{64}$")
            self.assertTrue(all(v>0 for v in entry["size_m"]),name)
            self.assertLessEqual(entry["triangles"],8000,name)

    def test_models_are_used_only_when_download_and_preparation_are_current(self):
        lock={"thing":{"files":{role:{"url":"https://example.invalid/"+role,"sha256":sha(role.encode())} for role in ROLES}}}
        with tempfile.TemporaryDirectory() as work:
            downloads,prepared=Path(work)/"downloads",Path(work)/"prepared";prepared.mkdir()
            MODELS["fetch"](lock,downloads,lambda url:url.rsplit("/",1)[1].encode())
            self.assertEqual(MODELS["prepared"](prepared,downloads,lock),{},"nothing prepared yet")
            (prepared/"thing.fbx").write_bytes(b"mesh")
            sources={n:sha((ROOT/"scripts"/n).read_bytes()) for n in ("prepare-pavone-models.py","pavone-models.lock.json")}
            report={"sources":sources,"models":{"thing":{"fbx":sha(b"mesh")}}}
            (prepared/"manifest.json").write_text(json.dumps(report))
            found=MODELS["prepared"](prepared,downloads,lock)
            self.assertEqual(set(found["thing"]),{"fbx","Color","Normal","Surface"})
            report["sources"]["prepare-pavone-models.py"]="0"*64
            (prepared/"manifest.json").write_text(json.dumps(report))
            self.assertEqual(MODELS["prepared"](prepared,downloads,lock),{},"an older preparation is stale")


class PlacementTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data=json.loads(STAGE["layout"]().read_bytes())
        cls.plain=DRESS["plan"](cls.data)
        cls.plan=DRESS["plan"](cls.data,SIZES)

    def test_every_piece_stays_inside_its_footprint_on_both_facings(self):
        for item in self.data["piazza"]["furniture"]:
            kind=item["kind"]
            if kind not in MODELS["RULES"]:continue
            rule=MODELS["RULES"][kind];x,y,height=item["size"]
            for width,depth in ((x,y),(y,x)):
                for seed in range(len(rule["models"])):
                    for name,(u,v,w),size,turn in MODELS["place"](kind,width,depth,height,seed,SIZES):
                        wide,deep=across_and_deep(size,turn)
                        self.assertLessEqual(abs(u)+wide/2,width/2+.001,(kind,name))
                        self.assertLessEqual(abs(v)+deep/2,depth/2+.001,(kind,name))
                        self.assertGreaterEqual(w-size[2]/2,rule.get("below",0)-.001,(kind,name))
                        self.assertLessEqual(w+size[2]/2,height*rule.get("rise",1)+.001,(kind,name))

    def test_no_model_is_badly_stretched(self):
        for q in self.plan["models"]:
            scale=[q["size"][i]/SIZES[q["model"]][i] for i in range(3)]
            self.assertLess(max(scale)/min(scale),1.8,(q["feature"],q["model"],q["size"]))

    def test_pieces_with_a_model_lose_their_primitive_shapes_but_keep_what_rests_on_them(self):
        self.assertEqual(self.plain["models"],[])
        self.assertGreater(len(self.plan["models"]),2000)
        self.assertLess(len(self.plan["parts"]),len(self.plain["parts"])-10000)
        self.assertGreater(len(self.plan["parts"]),50000,"the launcher's lower bound")
        def shapes(plan,kind,shape):return sum(q["feature"]==kind and q["shape"]==shape for q in plan["parts"])
        self.assertEqual(shapes(self.plan,"barrel","Cylinder"),0)
        self.assertEqual(shapes(self.plan,"chest","Cube"),0)
        self.assertGreater(shapes(self.plan,"table","Sphere"),0,"food stays on the table")
        self.assertGreater(shapes(self.plan,"planter","Sphere"),0,"plants stay in the pot")
        statues=sum(f["kind"]=="statue" for f in self.data["piazza"]["furniture"])
        self.assertEqual(shapes(self.plan,"statue","Cube"),statues*3,"every statue keeps its plinth")
        beds=sum(f["kind"]=="bed" for f in self.data["piazza"]["furniture"])
        self.assertEqual(shapes(self.plan,"bed","Cube"),beds*2,"every bed keeps its coverlet and turned sheet")
        self.assertEqual(shapes(self.plan,"bed","Sphere"),0,"and the model's own pillows")

    def test_models_stand_where_their_piece_stands(self):
        items=[f for f in self.data["piazza"]["furniture"] if f["kind"] in MODELS["RULES"]]
        for q in self.plan["models"]:
            box=world_bounds(q)
            self.assertTrue(any(f["kind"]==q["feature"] and
                    box[0][0]>=f["x"]-f["size"][0]/2-.002 and box[0][1]<=f["x"]+f["size"][0]/2+.002 and
                    box[1][0]>=f["z"]-f["size"][1]/2-.002 and box[1][1]<=f["z"]+f["size"][1]/2+.002 and
                    box[2][0]>=f["height"]-.002 for f in items),q)


class EditorRunTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        path=cls.path=STAGE["layout"]()
        ready=cls.ready={name:{role:Path(name+role) for role in ("fbx","Color","Normal","Surface")} for name in LOCK}
        cls.record,cls.report=STAGE["dress"](path,{},ready)
        cls.plain,cls.plain_report=STAGE["dress"](path,{})
        cls.plan=DRESS["plan"](json.loads(path.read_bytes()),SIZES)

    def batches(self):
        return [(mesh,material,transforms) for mesh,material,transforms in self.record.batches
                if getattr(mesh,"path","").rsplit("/",1)[-1].startswith("SM_Prop")]

    def test_every_planned_model_is_placed_with_its_own_material(self):
        self.assertEqual(sum(len(t) for _,_,t in self.batches()),len(self.plan["models"]))
        self.assertEqual(self.report["models"],len(self.plan["models"]))
        for mesh,material,_ in self.batches():
            self.assertEqual(material.path.replace("MI_","SM_"),mesh.path.rsplit("/",1)[-1])

    def test_every_placed_model_gets_its_levels_of_detail(self):
        self.assertEqual(set(self.record.lods),{mesh.path for mesh,_,_ in self.batches()})
        for settings in self.record.lods.values():
            self.assertEqual([s.percent_triangles for s in settings],[1.,.35,.12])
        self.assertEqual(self.record.warnings,[])

    def test_an_editor_that_cannot_simplify_still_dresses_the_piazza_and_says_so(self):
        def refuse(unreal):
            def new_object(cls):raise TypeError("cannot create it")
            unreal.new_object=new_object
        record,report=STAGE["dress"](self.path,{},self.ready,refuse)
        self.assertEqual(report["models"],len(self.plan["models"]))
        self.assertEqual(len(record.warnings),len({q["model"] for q in self.plan["models"]}))
        for warning in record.warnings:self.assertIn("MASKYR_PIAZZA_LODS_MISSING",warning)

    def test_a_centred_mesh_lands_on_its_planned_centre_at_its_planned_size(self):
        found=sorted((round(t.location.x),round(t.location.y),round(t.location.z),
            round(t.scale.x,3),round(t.scale.y,3),round(t.scale.z,3)) for _,_,ts in self.batches() for t in ts)
        planned=sorted((*(round(v*100) for v in q["center"]),
            *(round(q["size"][i]/SIZES[q["model"]][i],3) for i in range(3))) for q in self.plan["models"])
        for a,b in zip(found,planned):
            self.assertTrue(all(abs(x-y)<=1 for x,y in zip(a[:3],b[:3])) and all(abs(x-y)<.01 for x,y in zip(a[3:],b[3:])),(a,b))

    def test_without_prepared_models_nothing_changes(self):
        self.assertEqual(self.plain_report["models"],0)
        self.assertFalse([m for m in self.plain.materials if m.path.startswith("M_Prop")])
        self.assertGreater(self.plain_report["parts"],self.report["parts"])

    def test_the_launcher_downloads_and_prepares_before_dressing(self):
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8-sig")
        dressing=launcher.index("src/unreal/Editor/dress_piazza.py")
        self.assertLess(launcher.index("scripts/pavone-models.py"),dressing)
        self.assertLess(launcher.index("scripts/prepare-pavone-models.py"),dressing)


if __name__=="__main__":unittest.main()
