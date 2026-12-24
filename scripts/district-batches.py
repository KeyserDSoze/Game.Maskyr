"""Group collision-free district primitives by their exact rendering settings."""

BUCKETS=(1,2,3,4,6,8,12,16,24,32,48)

def tile_bucket(size):
    wanted=max(1.,max(size[0],size[1])/2 if size[2]<.5 else max(size)/2)
    return min(BUCKETS,key=lambda b:abs(b-wanted))

def key(part):
    if part.get("collision") is not False:raise ValueError("Only visual primitives can be batched")
    size=part["size"]
    floor=size[2]<=.05 or part["center"][2]<=.1 and part["shape"]=="Cylinder" and size[2]<=.2
    # Flames and lit linen must not occlude their own light, and flush paint casts nothing.
    shadow=size[2]>.1 and min(size[0],size[1])>.012 and part["tone"] not in ("LanternGlass","Flame","WindowDaylight")
    return (part["shape"],part["tone"],tile_bucket(size),floor,shadow)

def group(parts):
    groups={}
    for part in parts:groups.setdefault(key(part),[]).append(part)
    return [{"key":k,"parts":groups[k]} for k in sorted(groups)]


# Leave room for new visual groups while checking exact generated counts.
MIN_BATCHES=10
MAX_BATCHES=160

def district_parts(layout):
    from pathlib import Path
    import runpy
    root=Path(__file__).parent
    piazza=runpy.run_path(str(root/"piazza-dressing.py"))["plan"]
    boundaries=runpy.run_path(str(root/"district-boundaries.py"))["plan"]
    return piazza(layout)+boundaries(layout)

def facade_evidence(layout):
    from pathlib import Path
    import runpy
    source=Path(__file__).with_name("district-facades.py")
    planner=runpy.run_path(str(source))
    plan=planner["plan"](layout)
    parts=plan["parts"]
    return {"facadeRevision":planner["VERSION"],"facadeFaces":len(plan["faces"]),
            "facadeInstances":len(parts),"facadeBatches":len({(p["tone"],p["shape"]) for p in parts}),
            "facadeGripCount":plan["gripCount"],
            "facadeGripCourses":sum(p["feature"]=="grip-course" for p in parts)}

def validate_facade_report(layout,report):
    for field,count in facade_evidence(layout).items():
        if type(report.get(field)) is not int or report[field]!=count:
            raise ValueError(f"{field}: reported {report.get(field)!r}, expected {count}")

def validate_report(layout,report):
    parts=district_parts(layout)
    batches=group(parts)
    expected={"primitiveDecorations":len(parts),"primitiveBatches":len(batches)}
    for field,count in expected.items():
        if type(report.get(field)) is not int or report[field]!=count:
            raise ValueError(f"{field}: reported {report.get(field)!r}, expected {count}")
    if not MIN_BATCHES<=len(batches)<=MAX_BATCHES:
        raise ValueError(f"District batches {len(batches)} outside {MIN_BATCHES}–{MAX_BATCHES}")
    if len(parts)<len(batches):
        raise ValueError("District batches exceed primitive count")

if __name__=="__main__":
    import json
    import sys
    from pathlib import Path
    if len(sys.argv) not in (3,4) or (len(sys.argv)==4 and sys.argv[3]!="--facades"):
        sys.exit("Usage: district-batches.py <layout.json> <report.json> [--facades]")
    try:
        layout=json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig"))
        report=json.loads(Path(sys.argv[2]).read_text(encoding="utf-8-sig"))
        validate_report(layout,report)
        if len(sys.argv)==4:validate_facade_report(layout,report)
    except (OSError,ValueError,TypeError,KeyError) as error:
        sys.exit(f"Invalid district batch evidence: {error}")
