"""Check actual native CPU submission report structure, not an asserted performance target."""
import json
import math
from pathlib import Path
import sys

def validate(data):
    def require(ok):
        if not ok:
            raise ValueError("Invalid presentation benchmark evidence")
    require(isinstance(data,dict) and data.get("metric")=="cpu-submission")
    rows=data.get("samples")
    require(isinstance(rows,list) and len(rows)==3)
    for row,crowd in zip(rows,(100,200,300)):
        require(isinstance(row,dict) and row.get("crowd")==crowd and row.get("frames")==180)
        for key in ("instances","batches","overBudget"):
            value=row.get(key)
            require(type(value) in (int,float) and math.isfinite(value) and value==int(value))
        require(crowd*5<=row["instances"]<=crowd*24 and 1<=row["batches"]<=90 and 0<=row["overBudget"]<=180)
        values=[row.get(k) for k in ("p50Ms","p95Ms","maxMs")]
        require(all(type(v) in (float,int) and math.isfinite(v) and v>=0 for v in values))
        require(values[0]<=values[1]<=values[2])
    return rows

if __name__=="__main__":
    rows=validate(json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig")))
    for row in rows:
        print(f'{row["crowd"]} bodies: p50={row["p50Ms"]:.3f} ms p95={row["p95Ms"]:.3f} ms max={row["maxMs"]:.3f} ms')
