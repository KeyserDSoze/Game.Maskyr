"""Validate generated interior evidence against the current district planners."""
import hashlib
import json
from pathlib import Path
import runpy
import sys

SCRIPTS=Path(__file__).resolve().parent
PLANS=(
    ("district-storeys.py","storeyInstances","storeySourceSha256"),
    ("district-interior-stairs.py","interiorStairInstances","interiorStairSourceSha256"),
    ("district-renaissance-detail.py","classicalInstances","classicalSourceSha256"),
    ("district-daylight.py","daylightInstances","daylightSourceSha256"),
    ("district-flames.py","flameInstances","flameSourceSha256"),
    ("district-ceilings.py","ceilingInstances","ceilingSourceSha256"),
    ("district-gallery-arches.py","galleryArchInstances","galleryArchSourceSha256"),
)

def lights(layout):
    """Light counts follow the planners: openings, flames and the street shrines."""
    piazza=runpy.run_path(str(SCRIPTS/"piazza-dressing.py"))
    lighting=runpy.run_path(str(SCRIPTS/"district-lighting.py"))
    planned=lighting["scene_lights"](layout)
    windows=sum("width" in lighting["lantern"](l["feature"]) for l in planned)
    return {"windowLights":windows,"interiorLights":len(planned)-windows,
            "streetLights":len(piazza["tabernacle_sites"](layout))}

def expected(layout):
    result={}
    for filename,count_key,hash_key in PLANS:
        source=SCRIPTS/filename
        planned=runpy.run_path(str(source))["plan"](layout)
        result[count_key]=len(planned["parts"] if isinstance(planned,dict) else planned)
        result[hash_key]=hashlib.sha256(source.read_bytes()).hexdigest()
    result.update(lights(layout))
    return result

def validate(layout,report):
    errors=[]
    for key,value in expected(layout).items():
        actual=report.get(key)
        if isinstance(value,str):
            matches=isinstance(actual,str) and actual.lower()==value
        else:
            matches=type(actual) is int and actual==value
        if not matches:
            errors.append(f"{key}: expected {value}, received {actual!r}")
    if errors:
        raise ValueError("; ".join(errors))

if __name__=="__main__":
    if len(sys.argv)!=3:
        sys.exit("Usage: validate-district-interior-evidence.py <layout.json> <report.json>")
    try:
        layout,report=(json.loads(Path(p).read_text(encoding="utf-8-sig")) for p in sys.argv[1:])
        validate(layout,report)
    except (OSError,ValueError,TypeError,KeyError) as error:
        sys.exit(f"Invalid district interior evidence: {error}")
