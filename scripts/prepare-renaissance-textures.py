#!/usr/bin/env python3
"""Normalize downloaded ambientCG CC0 maps for the Unreal district validator."""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image

ASSETS = {
    "Masonry": ("PaintedPlaster007_1K-PNG","https://ambientcg.com/a/PaintedPlaster007"),
    "Paving": ("PavingStones141_1K-PNG","https://ambientcg.com/a/PavingStones141"),
    "Roofing": ("RoofingTiles014A_1K-PNG","https://ambientcg.com/a/RoofingTiles014A"),
}
CHANNELS = {"Color":"Color","Normal":"NormalDX","Roughness":"Roughness"}

def convert(source, output, channel):
    with Image.open(source) as image:
        if channel=="Roughness":
            image=image.convert("RGB")
        elif image.mode not in ("RGB","RGBA"):
            image=image.convert("RGB")
        else:
            image=image.copy()
        if image.size!=(1024,1024):
            image=image.resize((1024,1024),Image.Resampling.LANCZOS)
        if image.mode=="RGBA":
            image=image.convert("RGB")
        image.save(output,format="PNG",optimize=True,compress_level=9)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--ambient",required=True,type=Path)
    parser.add_argument("--output",required=True,type=Path)
    args=parser.parse_args()
    output=args.output.resolve()
    output.mkdir(parents=True,exist_ok=True)
    files={}
    sources={}
    for family,(folder,source_url) in ASSETS.items():
        root=args.ambient/folder
        if not root.is_dir():raise SystemExit(f"Missing ambientCG extraction: {root}")
        sources[family]={"source":source_url,"folder":root.name}
        for semantic,suffix in CHANNELS.items():
            candidates=list(root.glob(f"*_{suffix}.png"))
            if len(candidates)!=1:raise SystemExit(f"Expected one {family} {suffix} map, found {len(candidates)}")
            target=output/f"{family}{semantic}.png"
            convert(candidates[0],target,semantic)
            files[family+semantic]={"file":target.name,"sha256":hashlib.sha256(target.read_bytes()).hexdigest()}
    manifest={
        "version":1,
        "license":"CC0-1.0",
        "author":"ambientCG / Lennart Demes",
        "source":"https://ambientcg.com/",
        "licenseEvidence":"https://docs.ambientcg.com/license/",
        "files":files,
    }
    (output/"manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    (output/"sources.json").write_text(json.dumps({
        "provider":"ambientCG",
        "license":"CC0-1.0",
        "licenseEvidence":"https://docs.ambientcg.com/license/",
        "assets":sources,
        "conversion":"1K PNG; DirectX normals; roughness expanded from grayscale to RGB; PNG re-encoded without interlace"
    },indent=2),encoding="utf-8")
    print(f"RENAISSANCE_TEXTURES_READY={output}")

if __name__=="__main__":
    main()
