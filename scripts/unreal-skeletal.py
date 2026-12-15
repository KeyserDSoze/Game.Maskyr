"""Validate a locally authored/licensed Unreal character manifest before any import or renderer switch."""
import json
from pathlib import Path
import re
import sys

CHARACTERS=("noble","alchemist","mercenary","phantom")
EXPANDED_CHARACTERS=CHARACTERS+("merchant","scholar","artisan","pilgrim")
ANIMATIONS=("idle","walk","run","strike","hit","down","respawn","parry","climb","jump","stun")

EXPANDED_ANIMATIONS=ANIMATIONS+("talk_idle","talk_walk")

def require(ok):
    if not ok:
        raise ValueError("Invalid skeletal asset manifest")

def asset_path(value):
    require(isinstance(value,str) and len(value)<=256 and re.fullmatch(
        r"/Game/Maskyr/(?:Characters|Animations)/(?:[A-Za-z0-9_]+/)*[A-Za-z0-9_]+\.[A-Za-z0-9_]+",value))
    package,object_name=value.rsplit(".",1)
    require(package.rsplit("/",1)[1]==object_name)
    return value

def validate(data):
    require(isinstance(data,dict) and set(data)=={"version","skeleton","characters","animations"} and
            type(data["version"]) is int and data["version"] in (1,2))
    used={asset_path(data["skeleton"])}
    for key,names in (("characters",CHARACTERS if data["version"]==1 else EXPANDED_CHARACTERS),("animations",ANIMATIONS if data["version"]==1 else EXPANDED_ANIMATIONS)):
        group=data[key]
        require(isinstance(group,dict) and set(group)==set(names))
        for name in names:
            record=group[name]
            require(isinstance(record,dict) and set(record)=={"asset","source","license"})
            path=asset_path(record["asset"])
            require(path not in used)
            used.add(path)
            require(all(isinstance(record[k],str) and 0<len(record[k].strip())<=512 for k in ("source","license")))
    return data

if __name__=="__main__":
    validate(json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig")))
    print("Skeletal manifest structure verified; editor assets and licensing still require review.")
