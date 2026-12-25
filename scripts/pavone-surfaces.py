"""Photographic surfaces of the Piazza del Pavone (#323).

Poly Haven CC0 maps, pinned by URL and SHA-256 in pavone-surfaces.lock.json and downloaded
into the git-ignored art/local/. `python scripts/pavone-surfaces.py` fetches what is missing.
Without them the dressing keeps the plain surfaces.
"""
import hashlib
import json
from pathlib import Path
import sys
import urllib.request

HERE=Path(__file__).parent
LOCK=HERE/"pavone-surfaces.lock.json"
DIRECTORY=HERE.parent/"art/local/surfaces"
# Family: centimetres covered by one repeat, and the average albedo as a share of the plan's tone.
FAMILIES={"Plaster":(250.,.7),"Masonry":(200.,.6),"Paving":(200.,.4),"Roofing":(250.,.6),
          "Cotto":(120.,.5),"Wood":(110.,1.)}
# How much of the photograph's own colour variation survives around the plan's tone.
CHROMA=.6


def load():
    return json.loads(LOCK.read_text(encoding="utf-8"))


def target(directory,family,channel,item):
    return Path(directory)/(family+channel+Path(item["url"]).suffix)


def intact(path,item):
    return path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest()==item["sha256"]


def available(lock=None,directory=DIRECTORY):
    """{family: {channel: path}} when every pinned map is present and unchanged, otherwise {}."""
    result={}
    for family,entry in (lock or load()).items():
        for channel,item in entry["maps"].items():
            path=target(directory,family,channel,item)
            if not intact(path,item):return {}
            result.setdefault(family,{})[channel]=path
    return result


def download(url):
    request=urllib.request.Request(url,headers={"User-Agent":"maskyr-build"})
    with urllib.request.urlopen(request,timeout=120) as response:
        return response.read()


def store(path,item,get=download):
    """Download one pinned file unless it is already there; a wrong download never stays."""
    if intact(path,item):return
    data=get(item["url"])
    if hashlib.sha256(data).hexdigest()!=item["sha256"]:raise ValueError("Unexpected download: "+item["url"])
    path.parent.mkdir(parents=True,exist_ok=True)
    part=path.with_name(path.name+".part")
    part.write_bytes(data)
    part.replace(path)
    print("Downloaded "+path.name)


def fetch(lock=None,directory=DIRECTORY,get=download):
    directory=Path(directory)
    directory.mkdir(parents=True,exist_ok=True)
    for family,entry in (lock or load()).items():
        for channel,item in entry["maps"].items():
            store(target(directory,family,channel,item),item,get)


if __name__=="__main__":
    try:fetch()
    except (OSError,ValueError) as error:
        print("Photographic surfaces unavailable: %s"%error)
        sys.exit(1)
