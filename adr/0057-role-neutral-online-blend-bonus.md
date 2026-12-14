# ADR 0057 — Role-neutral online blend bonus

The previous online bonus counted only nearby civilians, so a resolved score could disclose a hidden classification. Reuse the public social similarity predicate: two other visible figures, current matching appearance, distance at most 2.8m, own and other pace at most 2m/s, pace difference at most 0.65m/s. Players, civilians and visible decoys are considered identically, including the potential victim. This is proximity rather than an occlusion check; strike geometry still requires its existing clear-line/facing/range checks. Server owns the evaluation. The practice cue describes current observed similarity, not a promise of successful strike or score. No ranked cue.

Keep existing +100/+150 hit values, penalties, cooldowns, settlement and score bounds. Poison remains unblended; offline practice retains its previous adapter. The change applies to the shared online practice/ranked-preview simulation and may alter scoring frequency or allow intentional group coordination; playtest and anti-farming review required. No claim of full role indistinguishability.

See #67 #25 #17 #53 #30. Source regressions authored first; verification deferred.
