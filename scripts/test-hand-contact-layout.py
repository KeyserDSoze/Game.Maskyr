"""Exercise the portable contact selector against the authored district."""
import json
from pathlib import Path
import subprocess
import sys

layout = json.loads((Path(__file__).parent / "fixtures/district-v3.json").read_text())
holds = layout["handholds"]
samples = []
for link in layout["links"]:
    if link["kind"] != "climb" or sum(abs(n) for n in link["outward"]) < .5:
        continue
    entry, exit_ = link["entry"], link["exit"]
    for phase in (.1, .25, .5, .75, .9):
        samples.append((entry[0], entry[1], entry[2] + phase * (exit_[2] - entry[2]), *link["outward"]))

lines = [str(len(holds))]
lines.extend(" ".join(map(str, (h["x"], h["z"], h["height"], *h["normal"]))) for h in holds)
lines.append(str(len(samples)))
lines.extend(" ".join(map(str, sample)) for sample in samples)
result = subprocess.run([sys.argv[1], "--layout"], input="\n".join(lines), text=True, capture_output=True, check=True)
total, either, both = map(int, result.stdout.split())
# Some climbs have no authored grip nearby. Keep those uncorrected.
assert total == len(samples) and either >= total * .25 and both >= total * .15, result.stdout
print(f"Authored climb samples with contact {either}/{total}, both hands {both}/{total}")
