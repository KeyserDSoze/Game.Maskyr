# Architecture

Status: initial design; operational ASP.NET Core host and PostgreSQL readiness probe implemented, build/test verification tracked in CI. Initial player identity/persistence module implemented; other application modules are pending. Reference: [Rystem.CommunicationServices](https://github.com/KeyserDSoze/Rystem.CommunicationServices).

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
Unity project manifest, runtime/editor/test assemblies and offline scene generator are committed; editor-generated settings, package lock and scene are pending licensed import. Backend projects use namespaces Game.Maskyr.*. Keep shared protocol versioned and compatible with the Unity runtime; use conformance fixtures or generated DTOs when direct assembly sharing is not compatible.

## Boundaries
Backend modular monolith (.NET 10 ASP.NET Core): Identity, Players, Catalog, Progression, Matchmaking, MatchResults. Domains owns invariants, Business owns use cases/ports, Infrastructures implements PostgreSQL/OIDC, Applications composes HTTP and auth. Separate processes for control plane and Unity dedicated simulation. No database or HTTP round trip in the simulation tick. Start with one deployable API and PostgreSQL; introduce Redis or orchestration only when evidence justifies it.

Unity client handles input, rendering, animation, localized UI and sound. Dedicated server controls movement, AI, ability validation, game mode lifecycle, combat, scoring and match outcomes. Start with a proposed 30 Hz tick and measure latency/cost. Reliable ordered messages for critical events; snapshots and interpolation/prediction as validated. Use short-lived scoped admission tickets; authenticated result submission; never trust client XP, positions or role claims. External remote avatars and NPCs share a network/presentation model; test metadata and update cadence for classification leaks.

## Extensibility
Game modes: definition + registered rules for lifecycle, targets, scoring, win conditions. Skills: versioned definition, activation validation, cooldown, target query, registered effect handlers. Stable IDs for all catalog entries; versioned match configuration and unlock policies. Unity assets are presentation bindings, not trusted rules. Make a second test mode/ability without modifying core orchestration. Use dependency injection and pure rule tests.

## Operational endpoints
The control plane exposes `/health/live` independently of storage and `/health/ready` with an authenticated `SELECT 1` against PostgreSQL. Business owns the database-probe port, Infrastructure implements it with Npgsql, and Applications hosts health checks. See [ADR 0002](../adr/0002-operational-health.md). The local stack binds API and database to loopback; Unity and identity services are pending.

## Persistence
PostgreSQL via Npgsql with explicit versioned SQL migrations (ADR 0003); EF Core remains an option. Players, external identities (issuer + subject unique), match results, immutable XP ledger (match ID + player ID unique), unlocks, content versions. Atomic settlement and concurrency tests. Store only required personal data. Credentials stay in local secret storage/env, not Git.

## Player identity
The player profile uses a stable internal UUID and exact issuer/subject external identity. A dedicated JWT API audience and HTTPS OIDC metadata validate bearer tokens. POST /api/players/me creates or retrieves the profile transactionally; email is not stored or used as identity. Missing issuer configuration rejects login. The opt-in local Keycloak provider supports code + PKCE via the local Python browser client. Real social-provider adapters, Unity login and sessions remain pending. See [ADR 0003](../adr/0003-player-identity.md).

## Progression rules
The immutable, versioned domain policy validates cumulative XP thresholds, victory/defeat rewards and catalog unlock definitions. Applications loads alpha-v1 from appsettings.json; no player XP write endpoint exists yet. The future trusted match-result handler must persist settlement atomically and preserve historical awards/unlocks across version changes. See [progression](progression.md) and [ADR 0004](../adr/0004-local-identity-and-progression.md).

## Durable progression
Migration 2 adds a nonnegative XP projection, a match/player award ledger and earned content. The internal settlement port serializes per-player writes with a row lock; the API exposes only a private read. A trusted match authority is required before settlement is wired to gameplay. See [ADR 0005](../adr/0005-persistent-progression.md).

## Offline crowd
Seeded route planning, pedestrian driver and shared player motor are separate Unity runtime components. PlayerBlend is a private local prototype; online authority, spatial indexing, navigation and relevance remain future work. See [crowd simulation](crowd-simulation.md).

## Multiplayer foundation
Durable PostgreSQL matchmaking and one-time admission are implemented; separate flat test arena uses shared portable rules at 30 Hz. No control-plane call on tick. See [multiplayer foundation](multiplayer-foundation.md), ADR 0012 and ADR 0013. Production Unity dedicated simulation/transport remain pending.

## Unreal migration boundary (#86)
Unreal 5.9 game, editor, dedicated server executable and experimental Win64 library targets coexist with the Unity reference. The public MatchHarness retains admission and private snapshot projection; it launches an isolated managed UnrealWorker that hosts the same C# AuthoritativeArena and directly invokes native C ABI world operations via IArenaWorld. Only geometry and collision are native; the engine does not score, authorize or persist matches. No per-query IPC, no C++ UObject handles crossing the ABI; private per-tick gateway bridge stays v5. Native loading is opt-in and fail closed. UELibrary startup/headless support, runtime staging, performance and native client remain unverified. See ADR 0074.

## Vertical exploration and contextual combat direction (#107–#109)
See [vertical city and assassination](vertical-city-and-assassination.md) and ADR 0083. Introduce independent height, bounded logical supports and traversal links, trusted swept 3D collision and floor-aware contact, server-owned windup/parry/stun in a separate versioned simulation. Portable reference rules now exist; live v1 arena, worker ABI and snapshots stay planar. Unreal v1 local lock and walk/run controls do not alter hit authority. Theft deferred #110.

## Vertical study implementation (#111 #112)
Canonical vertical district plus separate spatial ABI v1 (coexists with planar ABI v2), managed adapter and offline embedded probes. VerticalPracticeArena composes MatchSession, traversal/jump and contextual timeline; explicit v2 study intent/snapshot codecs and generated native fixtures. No live v2 socket or room selection; no fallback to managed reference world. See docs/vertical-city-and-assassination.md and ADR 0084.

## Local vertical multiplayer increment
Explicit exclusive Reference/Unreal v2 provider, four-slot practice admission and room ownership, versioned worker exchange, bounded output and terminal lease closure; no v2 ranked or progression. Separate native client mode with canonical map evidence, public motion and private parry. Moving authored crowd and interrupted fall recovery use the same physical port. See ADR 0085 and #113–#116.
