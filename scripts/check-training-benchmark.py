"""Validate the fixed neutral-human managed training benchmark, not balance/visual acceptance."""
import json
import math
import sys
from pathlib import Path

cases = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
levels = ("beginner", "standard", "expert")
expected = {(seed, level) for seed in (19, 43, 91) for level in levels}
assert len(cases) == len(expected)
assert {(case["seed"], case["difficulty"]) for case in cases} == expected
for case in cases:
    assert case["mode"] == "deathmatch" and case["world"] == "managed-reference"
    assert case["finished"] is True and case["ticks"] == 14400
    assert len(case["scores"]) == 4
    assert all(type(score) is int for score in case["scores"])
    for key in ("botWindupTicks", "botSocialTicks", "botPositiveScoreEvents",
                "botPenaltyEvents", "botTraversalTicks", "botElevatedTicks"):
        values = case[key]
        assert len(values) == 3 and all(type(x) is int and 0 <= x <= 14400 for x in values)
    assert sum(case["botWindupTicks"]) > 0
    assert len(case["botDistanceMetres"]) == 3
    assert all(math.isfinite(x) and x >= 1 for x in case["botDistanceMetres"])
    assert len(case["botMaximumHeightMetres"]) == 3
    assert all(math.isfinite(x) and 0 <= x <= 18 for x in case["botMaximumHeightMetres"])
    if case["difficulty"] != "expert":
        assert sum(case["botTraversalTicks"]) == 0
for level in levels:
    group = [c for c in cases if c["difficulty"] == level]
    print(level, "scores", [c["scores"] for c in group],
          "positive", sum(sum(c["botPositiveScoreEvents"]) for c in group),
          "penalties", sum(sum(c["botPenaltyEvents"]) for c in group),
          "traversal ticks", sum(sum(c["botTraversalTicks"]) for c in group),
          "max height", max(max(c["botMaximumHeightMetres"]) for c in group))
print("TRAINING_BENCHMARK_OK: nine completed neutral-human simulations; not a human balance verdict")
