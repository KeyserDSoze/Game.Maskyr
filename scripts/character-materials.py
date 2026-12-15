"""Map imported material slots back to original glTF palette, never player identity."""
import json
from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
NAMES=("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim")
def key(name):return re.sub(r"[^a-z0-9]","",str(name).lower())
def palette(name):
    if name not in NAMES:raise ValueError("Unknown character")
    doc=json.loads((ROOT/"art/characters"/(name+".gltf")).read_text())
    out={}
    for material in doc["materials"]:
        label=key(material["name"]);pbr=material["pbrMetallicRoughness"]
        out[label]={"color":pbr["baseColorFactor"],"roughness":pbr["roughnessFactor"],
            "metallic":pbr["metallicFactor"],"family":"Textile" if label in ("outercloth","innercloth","linen") else "Plain"}
    return out
def slot_key(labels,source):
    matches={k for k in source for label in labels if key(label).endswith(k)}
    if len(matches)!=1:raise ValueError("Unknown or ambiguous imported material "+str(labels))
    return next(iter(matches))
