# ADR 0052 — Role-neutral shared avatar motion

Use public entity identity to decorrelate bounded idle head yaw, body roll and shoulder pitch. Fade gestures smoothly with speed; no role, target, private ability state or gameplay classification. Keep headwear attached to the shared articulated head pivot. The same presentation rules apply to every network actor and decoy. Offline instances use local instance identity.

Smooth only rendered gait speed with a common exponential response, preserving actual simulation speed and existing audio cadence. Reset visual speed/phase after visibility changes or discontinuities; hidden replicated actors do not animate. No wire, score, input, collision or XP changes. Procedural rigid-part study, not final skinned art or human indistinguishability evidence.

See #59 #60 #24 #25 #30. Portable and Unity test sources precede implementation; execution deferred.
