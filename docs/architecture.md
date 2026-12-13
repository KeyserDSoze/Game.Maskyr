# Architecture

Status: initial design, implementation pending. Reference: [Rystem.CommunicationServices](https://github.com/KeyserDSoze/Rystem.CommunicationServices).

## Repository layout
```text
Game.Maskyr.slnx
global.json
Directory.Build.props
AGENTS.md
src/
  backend/
    Domains/
    Business/
    Infrastructures/
    Applications/
  unity/                         # one Unity project, client + dedicated server build
    Assets/Maskyr/
      Runtime/
      Editor/
      Art/
      Audio/
      Localization/
      Tests/EditMode/
      Tests/PlayMode/
    Packages/
    ProjectSettings/
  shared/                        # portable protocol/schema; no net10 Unity dependency
tests/
  backend/
    Domains.Tests/
    Business.Tests/
    Applications.Tests/
    Infrastructures.Tests/
  multiplayer/
scripts/
adr/
docs/
.github/workflows/
```
Unity-generated project and test directories are planned until editor bootstrap. Backend projects use namespaces Game.Maskyr.*. Keep shared protocol versioned and compatible with the Unity runtime; use conformance fixtures or generated DTOs when direct assembly sharing is not compatible.

## Boundaries
Backend modular monolith (.NET 10 ASP.NET Core): Identity, Players, Catalog, Progression, Matchmaking, MatchResults. Domains owns invariants, Business owns use cases/ports, Infrastructures implements PostgreSQL/OIDC, Applications composes HTTP and auth. Separate processes for control plane and Unity dedicated simulation. No database or HTTP round trip in the simulation tick. Start with one deployable API and PostgreSQL; introduce Redis or orchestration only when evidence justifies it.

Unity client handles input, rendering, animation, localized UI and sound. Dedicated server controls movement, AI, ability validation, game mode lifecycle, combat, scoring and match outcomes. Start with a proposed 30 Hz tick and measure latency/cost. Reliable ordered messages for critical events; snapshots and interpolation/prediction as validated. Use short-lived scoped admission tickets; authenticated result submission; never trust client XP, positions or role claims. External remote avatars and NPCs share a network/presentation model; test metadata and update cadence for classification leaks.

## Extensibility
Game modes: definition + registered rules for lifecycle, targets, scoring, win conditions. Skills: versioned definition, activation validation, cooldown, target query, registered effect handlers. Stable IDs for all catalog entries; versioned match configuration and unlock policies. Unity assets are presentation bindings, not trusted rules. Make a second test mode/ability without modifying core orchestration. Use dependency injection and pure rule tests.

## Persistence
PostgreSQL via EF Core/Npgsql proposed. Players, external identities (issuer + subject unique), match results, immutable XP ledger (match ID + player ID unique), unlocks, content versions. Atomic settlement and concurrency tests. Store only required personal data. Credentials stay in local secret storage/env, not Git.
