"""Real 3D props for the Piazza del Pavone (#324): what is downloaded and where each one goes.

Poly Haven CC0 models, pinned in pavone-models.lock.json and downloaded into the git-ignored
art/local/. `python scripts/pavone-models.py` fetches what is missing. A model takes the place
of a piece the layout already owns, inside its footprint, so collision never changes.
"""
import hashlib
import json
from pathlib import Path
import runpy
import sys

HERE=Path(__file__).parent
LOCK=HERE/"pavone-models.lock.json"
DIRECTORY=HERE.parent/"art/local/models"
pinned=runpy.run_path(str(HERE/"pavone-surfaces.py"))

TABLE={"models":("WoodenTable_01",),"copies":(2,1,1),"above":1.}
# Per furniture kind: the models (one is picked per piece), the most copies across, deep and high,
# and which primitive parts stay: `above` a share of the height (what lies on top), `between` two
# shares (bedding), or `below` a height in metres (a plinth, on which the model then stands).
RULES={
    "barrel":{"models":("wine_barrel_01",)},
    "tavern_barrel":{"models":("wine_barrel_01",),"copies":(2,1,1)},
    "crate":{"models":("wooden_crate_01","wooden_crate_02"),"copies":(2,2,3),"above":.95},
    "chest":{"models":("treasure_chest",)},
    "cassone":{"models":("gallinera_table",),"above":1.},
    "bench":TABLE,"table":TABLE,"table_long":TABLE,"communal_table":TABLE,"kitchen_table":TABLE,
    "banquet_table":TABLE,"preparation_table":TABLE,"cutting_table":TABLE,"desk":TABLE,
    "chair":{"models":("gallinera_chair",)},
    # A bed may be turned to lie along its footprint, and its posts may stand a little higher.
    # Turned along its footprint with the head at the piece's right hand; at this rise its
    # mattress is 0.43 m high, where sleepers are drawn. The coverlet and turned sheet stay on it.
    "bed":{"models":("GothicBed_01",),"turn":True,"rise":1.5,"between":(.43,.45)},
    "wardrobe":{"models":("GothicCabinet_01",)},
    "washtub":{"models":("wooden_bucket_02",),"above":.7},
    "dye_vat":{"models":("wooden_bucket_02",),"above":.75},
    "planter":{"models":("planter_pot_clay",),"above":.8},
    # Statues keep their proportions.
    "statue":{"models":("gothic_statue","marble_bust_01"),"below":.75,"uniform":True},
}


def load():
    return json.loads(LOCK.read_text(encoding="utf-8"))


def target(directory,name,item):
    return Path(directory)/name/item["url"].rsplit("/",1)[1]


def fetch(lock=None,directory=DIRECTORY,get=pinned["download"]):
    for name,entry in (lock or load()).items():
        for item in entry["files"].values():
            pinned["store"](target(directory,name,item),item,get)


def prepared(directory,downloads=DIRECTORY,lock=None):
    """{name: {"fbx","Color","Normal","Surface"}} when the download and the Blender step are both
    complete and match the current sources, otherwise {}."""
    directory=Path(directory)
    manifest=directory/"manifest.json"
    if not manifest.is_file():return {}
    report=json.loads(manifest.read_text(encoding="utf-8"))
    lock=lock or load()
    for name in ("prepare-pavone-models.py",LOCK.name):
        if report["sources"].get(name)!=hashlib.sha256((HERE/name).read_bytes()).hexdigest():return {}
    result={}
    for name,entry in lock.items():
        fbx=directory/(name+".fbx")
        maps={role:target(downloads,name,entry["files"][role]) for role in ("Color","Normal","Surface")}
        if name not in report["models"] or not pinned["intact"](fbx,{"sha256":report["models"][name]["fbx"]}):return {}
        if not all(pinned["intact"](path,entry["files"][role]) for role,path in maps.items()):return {}
        result[name]={"fbx":fbx,**maps}
    return result


def fit(model,space,most):
    """Copies across, deep and high, and their scales, that distort the model least."""
    best=None
    for nx in range(1,most[0]+1):
        for ny in range(1,most[1]+1):
            for nz in range(1,most[2]+1):
                count=(nx,ny,nz)
                scale=[space[i]/(count[i]*model[i]) for i in range(3)]
                score=max(scale)/min(scale)*(1+.04*(nx*ny*nz-1))
                if best is None or score<best[0]:best=(score,count,scale)
    return best


def place(kind,width,depth,height,seed,sizes):
    """Models for one piece in its own axes (u right, v front, w up from its foot), or None.

    Each entry is (model, centre, size along the model's own x, y, z, quarter turn in degrees).
    """
    rule=RULES.get(kind)
    if not rule or any(name not in sizes for name in rule["models"]):return None
    name=rule["models"][seed%len(rule["models"])]
    model=sizes[name]
    foot=rule.get("below",0.)
    space=(width,depth,(height-foot)*rule.get("rise",1.))
    if rule.get("uniform"):
        scale=min(space[i]/model[i] for i in range(3))
        return [(name,(0.,0.,foot+model[2]*scale/2),tuple(v*scale for v in model),0)]
    turns=(0,90) if rule.get("turn") else (0,)
    fits=[]
    for turn in turns:
        turned=(model[1],model[0],model[2]) if turn else model
        fits.append((*fit(turned,space,rule.get("copies",(1,1,1))),turn,turned))
    _,(nx,ny,nz),scale,turn,turned=min(fits,key=lambda f:f[0])
    result=[]
    for i in range(nx):
        for j in range(ny):
            for k in range(nz):
                centre=(-width/2+(i+.5)*width/nx,-depth/2+(j+.5)*depth/ny,foot+(k+.5)*space[2]/nz)
                size=tuple(turned[a]*scale[a] for a in range(3))
                result.append((name,centre,(size[1],size[0],size[2]) if turn else size,turn))
    return result


def substitute(canvas,start,frame,kind,width,depth,height,seed,sizes):
    """Swap the primitive parts drawn since `start` for models, keeping what rests on or under them."""
    placements=place(kind,width,depth,height,seed,sizes)
    if placements is None:return
    rule=RULES[kind]
    def stays(part):
        rise=part["center"][2]-frame.base
        if "above" in rule:return rise>=rule["above"]*height-.001
        if "between" in rule:
            low,high=rule["between"]
            return low*height<=rise+.001 and rise<=high*height+.001
        return "below" in rule and rise<rule["below"]
    canvas.parts[start:]=[part for part in canvas.parts[start:] if stays(part)]
    for name,(u,v,w),size,turn in placements:
        largest=max(size)
        # A model faces +Y once imported; the frame's yaw points out of the piece's front.
        canvas.models.append({"model":name,"center":[round(float(value),4) for value in frame.at(u,v,w)],
            "size":[round(float(value),4) for value in size],"rotation":[0,round((frame.yaw-90+turn)%360,3),0],
            "cull":9000 if largest<1. else 0,"feature":kind,"collision":False})


if __name__=="__main__":
    try:fetch()
    except (OSError,ValueError) as error:
        print("3D models unavailable: %s"%error)
        sys.exit(1)
