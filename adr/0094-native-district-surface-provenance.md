# ADR 0094 — Versioned district textures and local asset provenance

Status: accepted for source implementation; native acceptance pending (#145).

Context: The existing map is authoritative box geometry with visual overlays. Generic surface noise repeated twice across every box underrepresents masonry and paving. The social identities and collision model must remain independent of graphics. External assets must be licensed and must not become an implicit build dependency.

Decision: Add deterministic original PBR defaults and an opt-in six-channel CC0 local manifest with source, author, license evidence and SHA-256 verification. Use content-derived texture/material package names and a separate generated directory; bind through visual-only canonical-box material instances with a repeat proportional to the longest dimension. Reuse the existing material graph and keep the existing rig/appearance contract. Fail closed on bad optional content. Keep full testing opt-in and retain a native screenshot/performance gate.

Consequences: Default package needs no external files or purchases. Optional packs are manually evaluated, not license-certified by code. Cube UV anisotropy remains unresolved. Original and optional art are not photogrammetry or new character mesh assets. Static flush dressing no longer casts shadows; actual performance and visual quality need measurement. See docs/native-art-revision-3.md.
