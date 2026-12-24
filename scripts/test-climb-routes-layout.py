"""Check the portable climb route lookup against every authored climb in the district."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
# CI passes the binary it built; run alone, the check builds its own.
binary = sys.argv[1] if len(sys.argv) > 1 else str(Path(tempfile.mkdtemp()) / "body-motion")
if len(sys.argv) == 1:
    subprocess.run(["g++", "-std=c++17", "-Wall", "-Wextra", "-Werror", "-I" + str(root / "src/unreal/Source/Maskyr/Public"),
                    str(root / "scripts/test-body-motion.cpp"), "-o", binary], check=True)
layout = json.loads((Path(__file__).parent / "fixtures/district-v3.json").read_text())
climbs = [link for link in layout["links"] if link["kind"] == "climb" and link["exit"][2] > link["entry"][2]
          # Long wall-less links are interior stairs, which the client walks.
          and not (link["exit"][2] - link["entry"][2] >= 2 and sum(abs(n) for n in link["outward"]) < .5
                   and sum((a - b) ** 2 for a, b in zip(link["entry"][:2], link["exit"][:2])) >= 9)]
lines = [str(len(climbs))]
lines.extend(" ".join(map(str, [len(link["path"])] + [v for point in link["path"] for v in point])) for link in climbs)
result = subprocess.run([binary, "--layout"], input="\n".join(lines), text=True, capture_output=True)
assert result.returncode == 0, result.returncode
walls, hops = map(int, result.stdout.split())
assert walls + hops == len(climbs) and walls > 500 and hops > 0, result.stdout
edges = layout["hangEdges"]
lines = [str(len(edges))]
lines.extend(" ".join(map(str, [*edge["a"], *edge["b"], *edge["outward"], int(edge["wall"])])) for edge in edges)
result = subprocess.run([binary, "--ledges"], input="\n".join(lines), text=True, capture_output=True)
assert result.returncode == 0, result.returncode
assert int(result.stdout) == len(edges) > 300, result.stdout
print(f"Authored climbs recognised: {walls} walls, {hops} hops; hang edges: {len(edges)}")
