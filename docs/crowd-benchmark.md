# Repeatable simulation benchmark

Run from the root with .NET 10:

    dotnet run --project src/tools/MatchHarness -c Release -- --benchmark

For the real Unity worker, build with scripts/unity-server.sh or unity-server.ps1, then set Harness__SceneExecutable to its absolute path and run:

    dotnet run --project src/tools/MatchHarness -c Release -- --scene-benchmark

Each case starts four actors plus 100/200/300 NPCs, fixed seed 42, 30 warmup steps and 300 measured steps, four movement intents and periodic strike/smoke. JSON reports startup, median/p95/max elapsed per advancement including snapshot serialization and (for worker) IPC/polling, count over nominal 33.3ms budget, max binary snapshot bytes. Runs are sequential, unpaced throughput/latency exercises, not a 30Hz wall-clock scheduling test. Does not report rendering FPS, bandwidth or production concurrency. Unity scene benchmark requires built licensed editor output. Record machine, OS, SDK/editor version, build configuration and reports before judging target density. No results claimed until executed. See #8 #16 #26 #30.

The crowd hot-path update (#57) removes per-junction candidate arrays, uses a fixed 525-cell occupancy buffer and adds a nearest-cell fast path. Re-run both existing benchmarks at the next explicit verification checkpoint; compare startup, median/p95/max and tick-budget overruns on the same machine and revision. No numerical improvement claimed without measurements.

The authoritative strike/Poison target scan (#68) now retains a single best clear candidate, compares with the portable ordering (alignment, distance, public ID), and skips world occlusion checks for ineligible or already dominated contenders. No temporary observation list or second lookup. Compare the existing 100/200/300-agent scenarios and native worker before claiming reduced frame time or allocation rate.

Native occlusion update (#74): one 32-hit buffer per Unity world replaces RaycastAll allocation. Overflow rejects rather than relying on incomplete hit order. Profile native queries and frame/tick cost at the next explicit verification checkpoint; no numerical improvement claimed.
