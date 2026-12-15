"""Real editor asset gate, not a generator or automatic license approval."""
import hashlib
import json
import os
from pathlib import Path
import runpy
import unreal

validator=runpy.run_path(str(Path(__file__).resolve().parents[3]/"scripts/unreal-skeletal.py"))
manifest=Path(os.environ["MASKYR_SKELETAL_MANIFEST"])
raw=manifest.read_bytes()
data=validator["validate"](json.loads(raw.decode("utf-8-sig")))
skeleton=unreal.load_asset(data["skeleton"])
if not isinstance(skeleton,unreal.Skeleton):
    raise RuntimeError("Shared skeleton missing")
for group,kind in (("characters",unreal.SkeletalMesh),("animations",unreal.AnimSequence)):
    for name,record in data[group].items():
        asset=unreal.load_asset(record["asset"])
        if not isinstance(asset,kind):
            raise RuntimeError("Missing or incorrect asset: "+name)
        linked=asset.get_editor_property("skeleton")
        if not linked or linked.get_path_name()!=skeleton.get_path_name():
            raise RuntimeError("Incompatible skeleton: "+name)
        if group=="animations" and not 0<asset.get_play_length()<=30:
            raise RuntimeError("Invalid animation duration: "+name)
result={"manifestSha256":hashlib.sha256(raw).hexdigest(),"characters":len(data["characters"]),
        "animations":len(data["animations"]),"sharedSkeleton":True}
Path(os.environ["MASKYR_SKELETAL_REPORT"]).write_text(json.dumps(result),encoding="utf-8")
unreal.log("MASKYR_SKELETAL_ASSETS_VALIDATED")
