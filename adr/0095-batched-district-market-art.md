# ADR 0095 — Batched visual-only market details

Status: accepted for visual source implementation; geometry batching deferred pending UE 5.9 validation (#147).

Context: The canonical Hollow District has clear collision and traversal contracts but looks visually repetitive. Adding each ornament as a separate world actor increases editor object count and can increase render submission overhead. Market props must preserve the authoritative level geometry.

Decision: Generate a bounded set of deterministic awning and guild-sign parts from the canonical layout. Restrict pieces to named assemblies, validate their rotated extents, and mark them collision-free. Preserve the existing one-actor-per-detail editor path until UE 5.9 can execute and validate a material-preserving mesh merge. Mark the deferred state in generation evidence. Do not report a reduction in actors or frame time before the native run and capture.

Consequences: Portable tests validate the bounded domain plan without starting the editor. A future native run must confirm API compatibility, saved bounds, material slots, cook inclusion, visual readability and frame time before enabling batching. No outside asset license or purchase is introduced by this pass. See [native-art-revision-4.md](../docs/native-art-revision-4.md).
