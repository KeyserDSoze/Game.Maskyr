# The Hollow City — art study 01

This is an original generated environment study, not final game art or a second map. Open Unity 6000.0.62f1 and select Maskyr > Create Hollow City art study. The menu creates a separate scene at Assets/Maskyr/Scenes/HollowCityArtStudy.unity and reusable assets under GeneratedArt; it opens the existing scene rather than overwriting. Save/commit generated files and metadata after review. It does not modify the Deathmatch scene or build scene list. Walk with WASD or left stick. The art study contains one walker, not a match.

Architecture: five semicircular stone arch meshes, column/plinth rhythm, walkable arcade, upper facade with windows and shutters, side houses, cornices, terracotta roof edges, market stalls, paved courtyard and fountain. Procedural masonry/plaster albedo and color variation, shared lit materials with metallic/smoothness settings; no scanned PBR normal/roughness maps, baked GI, finished foliage or rigged character yet. Built-in Standard or active HDRP/Lit selected on first generation; no pipeline activated automatically. If switching pipeline after generation, use the Unity migration tools and review materials. HDRP volume, sky/exposure, light units and shadow settings require editor review. The initial directional lighting and ambient colors are a starting point, not verified cinematic output.

Audio: original deterministic synthetic water/wind approximation at the fountain, mono loop and spatial AudioSource. Not a real crowd recording, final audio or music. No role-specific audio cues. Listen in editor before accepting.

## Review and next deliverable
Capture fixed screenshots (arrival view, arcade from side, stall detail, fountain, shaded passage) at agreed 1080p and quality settings. Inspect clipping, tiling, texture detail, scale, silhouettes, lighting/exposure, motion and audio loop. Profile GPU/CPU frame time with Profiler and Frame Debugger; record PC and editor version. Replace procedural surfaces with original/licensed PBR sets, add rigged Noble/Alchemist/Mercenary/Phantom shared avatar pipeline, HDRP volume, baked/probe lighting, mesh LODs, animation and sound layers. No release-quality claim until actual screenshots, listening review and measured frame data exist.

See ADR 0010 and issues #7 #23 #24 #28 #30.
