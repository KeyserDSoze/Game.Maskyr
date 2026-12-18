# ADR 0049 — Varied crowd routines and spatial smoke detours

Seed three private civilian styles (commuter, visitor, browser), with bounded base pace and landmark/ordinary pause rates. Separate style, route and dwell random draws. Preserve congestion and world collision. No style field in public entities.

At clear navigation graph junctions, consider only the ordinary public live smoke circles. Evaluate intended and adjacent edges by segment intersection plus normalized endpoint penetration. Retain the normal route unless another edge strictly reduces exposure; avoid backtracking on equal improved alternatives where possible. Reset the destination only on detour. No forced player movement, mid-edge teleport, score change or owner information. A covered junction may offer no better edge; expiry restores normal decisions. Behavioral differences remain observable through motion; native balance and social-stealth acceptance remain pending.

See #54 #55 #8 #25 #26 #30. Full tests deferred to an explicit checkpoint.
