# Progression — alpha-v1

Status: pure domain policy and application configuration implemented; persistence and match settlement pending.

The server-side policy evaluates cumulative XP and determines level, next threshold and unlocked content. Victory and defeat both reward XP; victory must award more. The initial proposed values (not playtested) are 100 XP for victory and 40 XP for defeat. Only completed, authorized match results may eventually invoke settlement. No client-facing grant endpoint exists.

Configuration: src/backend/Applications/appsettings.json, section Progression. Stable catalog IDs are independent of localization and presentation. Ten cumulative thresholds: 0, 250, 500, 750, 1000, 1250, 1500, 1750, 2000, 2250. Final level is capped; cumulative XP can continue to grow. Unlock values: noble (1), alchemist (3), mercenary (6), phantom (10); disguise (1), smoke (1), decoy (2), morph (3), reveal (4), poison (5), silence (7), blink (9). Names, balance and character art are provisional. All players get a character and two skills at level 1; more content is sidegrades, not stat advantages.

Domain tests cover boundaries, overflow, cross-level rewards, invalid policy and immutable inputs. Configuration integration test checks the actual initial catalog. Persistent XP, exactly-once settlement and retained unlocks across policy versions are the next milestone; draw, disconnect and anti-farming rules must be defined before public play. See #6 #21 #22.
