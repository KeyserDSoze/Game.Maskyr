# ADR 0082 — Canonical geometry export for Unreal review

Export the shared C# ArenaLayout rather than maintain another independent collision map. Convert metres into Unreal centimetres, validate finite bounds and clear spawns, create actual static collision boxes and floor in a separate editor map, verify actor bounds and bind generation evidence to the input hash. Refuse overwrites. The report explicitly does not certify a built NavMesh. Bake and execute the six native route audits before considering a routing change. Keep ABI v2 and C# routing unchanged. #106 #103.
