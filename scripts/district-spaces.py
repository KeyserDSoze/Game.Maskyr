"""Every enclosed interior of the district, as the lighting and finishing planners see it.

Coordinates are metres: X/Z ground plane with height in component 2. A space is
bounded by the inner faces of its walls.
"""
import runpy
from pathlib import Path

stairs=runpy.run_path(str(Path(__file__).with_name("district-stair-paths.py")))

# A room lived in by a family: painted walls and a devotional image.
DWELLING=("chamber","household","noble")

def _space(key,kind,block,lo,hi,floor,ceiling,holes=()):
    return {"key":key,"kind":kind,"block":block,"min":list(lo),"max":list(hi),
            "floor":floor,"ceiling":ceiling,"holes":[list(h) for h in holes if h]}

def spaces(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result=[]
    for r in data["rooms"]:
        result.append(_space(f"shop-{r['block']}","shop",r["block"],r["min"],r["max"],0,r["height"]))
    for l in data["lofts"]:
        result.append(_space(f"loft-{l['surface']}",("hall","chamber","household")[l["kind"]],l["block"],
            l["min"],l["max"],l["floor"],l["ceiling"],[stairs["loft_well"](l)]))
    for f in data["storeys"]:
        result.append(_space(f"storey-{f['surface']}","chamber",f["block"],f["min"],f["max"],
            f["floor"],f["ceiling"],[stairs["storey_well"](data,f)]))
    house=data["palazzo"]
    for index,b in enumerate(data["buildings"]):
        if b["kind"] not in ("house","palazzo"):continue
        noble=b["kind"]=="palazzo"
        lo=[v+.2 for v in b["min"]];hi=[v-.2 for v in b["max"]]
        if noble:
            levels=((0,house["upper"]-.2,()),(house["upper"],house["roof"]-.2,(house["lowerStairwell"],)))
        else:
            cx=(b["min"][0]+b["max"][0])/2;cz=(b["min"][1]+b["max"][1])/2
            levels=((0,2.9,()),(3,5.9,((cx-1.2,cx+1.2,cz-1.8,cz+2.7),)))
        for level,(floor,ceiling,holes) in enumerate(levels):
            result.append(_space(f"{'palazzo' if noble else 'house'}-{level}",
                "noble" if noble else "household",index,lo,hi,floor,ceiling,holes))
    return result
