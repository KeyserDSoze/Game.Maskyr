"""Resize the selected Quaternius character textures into a hash-pinned local manifest."""
import argparse
import hashlib
import json
import runpy
from pathlib import Path
from PIL import Image

root=Path(__file__).resolve().parents[1]
plan=runpy.run_path(str(root/"scripts/renaissance-characters.py"))
parser=argparse.ArgumentParser()
parser.add_argument("--source",default=str(root/"art/local/characters"))
parser.add_argument("--output",default=str(root/"art/local/characters/textures"))
args=parser.parse_args()
output=Path(args.output)
output.mkdir(parents=True,exist_ok=True)
manifest={}
for name,(path,size) in plan["textures"](args.source).items():
    if not path.is_file() or path.is_symlink() or path.stat().st_size==0:
        raise SystemExit(f"Missing Quaternius texture: {path}")
    target=output/f"T_{name}.png"
    with Image.open(path) as image:
        image=image.convert("RGBA" if name.startswith("Hair") and name.endswith("Base") else "RGB")
        if max(image.size)>size:image=image.resize((size,size),Image.LANCZOS)
        image.save(target,optimize=True)
    manifest[name]={"file":target.name,"size":list(image.size),
        "sourceSha256":hashlib.sha256(path.read_bytes()).hexdigest(),"sha256":hashlib.sha256(target.read_bytes()).hexdigest()}
(output/"manifest.json").write_text(json.dumps({"version":plan["VERSION"],"license":"CC0-1.0","textures":manifest},indent=2),encoding="utf-8")
print(f"MASKYR_CHARACTER_TEXTURES_READY count={len(manifest)}")
