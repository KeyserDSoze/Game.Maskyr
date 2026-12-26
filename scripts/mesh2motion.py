"""The CC0 Mesh2Motion clips the characters use, fetched once into art/local/ and checked.

Run: python mesh2motion.py FOLDER
"""
import hashlib
import sys
import urllib.request
from pathlib import Path

COMMIT="342da14956893dab0d2a4687588c2ce09f423e01"
SOURCE="https://github.com/Mesh2Motion/mesh2motion-app"
FOLDER="static/assets/human/animations"
CLIPS={
    "climb-wall":"2b12e8d24b772cf4aacc0e4bc69e6d495c904aa161191664e9312c152c89dc19",
    "dagger-stab":"58f1214a39a170d5eeb1f5819676ed1e9f137b31d97f3491605eadf763859a71",
    "death-a":"b2cd811cf25dd0d669b1884bac6a3a292d441eff197ea72a707b2f43a492cf14",
    "freefall":"af892d3b93bdaa937197a80b70c9dba1593f2fcc136324603a422b8288651df8",
    "jump-running":"cb589939d4eb6324527c126c52ddf19f8ac1c7aea43395d08f6e5423034b07ab",
    "land-three-point":"a69e0a003e65357172b59d7583055637789b3e0697450eabbe3b00bc2e0e7063",
    "ledge-climb-up":"83cf0561c16640cbf51b7867ba2223e847c9051dfe2df2a82b353ab91538791e",
    "ledge-hang":"b5c82bae80a02e74dec3f95c4a01227a78042aa9f356eefde245e24bbdac4bb4",
}


def ensure(folder,fetch=None):
    """Download what is missing and refuse anything that is not the pinned file."""
    folder=Path(folder)
    folder.mkdir(parents=True,exist_ok=True)
    fetch=fetch or (lambda url:urllib.request.urlopen(url,timeout=60).read())
    for name,expected in CLIPS.items():
        path=folder/(name+".glb")
        if path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest()==expected:continue
        url="https://raw.githubusercontent.com/Mesh2Motion/mesh2motion-app/%s/%s/%s.glb"%(COMMIT,FOLDER,name)
        data=fetch(url)
        if hashlib.sha256(data).hexdigest()!=expected:raise RuntimeError("Unexpected Mesh2Motion file: "+name)
        path.write_bytes(data)
    return folder


if __name__=="__main__":
    print("MASKYR_MESH2MOTION_READY "+str(ensure(sys.argv[1])))
