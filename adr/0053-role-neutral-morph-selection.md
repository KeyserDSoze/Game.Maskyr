# ADR 0053 — Role-neutral Morph appearance selection

The previous civilian-only eligibility condition could expose hidden classification through a successful cast or cooldown. Select among all other visible bodies (players, civilians, decoys) within three metres and with the existing clear-line/smoke checks. Nearest distance then public entity ID breaks ties. Copy the selected body's current public appearance, even if it matches the caster. No hidden-role filter or fallback.

Keep existing duration, cooldown, loadout validation, no-target rejection, scoring and progression. This intentionally changes Morph target eligibility in the shared practice/ranked-preview simulation; competitive tuning and native review are pending. Does not claim elimination of other observable behavioral or ability side channels.

See #61 #20 #25 #56 #30. Source regressions authored first; full verification deferred.
