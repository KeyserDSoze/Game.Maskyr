# MASKYR

**Trust no one.**

Maskyr is an original online social-stealth PvP game: blend into crowds, read behavior, deceive rivals and strike without exposing yourself.

## First playable vertical slice

- One original, visually polished map; exactly four playable character archetypes.
- Configurable crowd density; believable NPCs and indistinguishable presentation.
- Modular game modes and skills; Deathmatch is the proposed first mode.
- Social sign-in, matchmaking, authoritative matches and persistent player progression.
- Positive XP for completed wins and losses, with greater rewards for wins; levels unlock characters and skills.
- Italian and English from day one; immersive spatial audio, soundscape and accessible subtitles.
- Visual ambition comparable to Assassin's Creed-era reference quality, subject to explicit art reviews and performance validation; original/licensed assets only.

## Engineering

Unity client and dedicated match server; ASP.NET Core **.NET 10** control plane; PostgreSQL; local Docker Compose. Unity's own supported runtime is separate from .NET 10. DDD repository layout inspired by [Rystem.CommunicationServices](https://github.com/KeyserDSoze/Rystem.CommunicationServices).

Read [AGENTS.md](AGENTS.md), [architecture](docs/architecture.md), [game design](docs/game-design.md), [testing](docs/testing.md), [ADR 0001](adr/0001-foundation.md) and [local development](scripts/README.md).

## Status

Engineering foundation in progress: ASP.NET Core health endpoints, PostgreSQL probe, local API/database Docker Compose, xUnit domain, HTTP and PostgreSQL integration tests and backend CI are committed. Build/test evidence is tracked in GitHub Actions and issues #11, #12 and #30. Player UUID persistence, versioned schema migration and JWT bearer validation are implemented; an opt-in local Keycloak OIDC stack and versioned progression rules are implemented; full social OAuth login, a playable Unity build and authoritative match-server integration remain pending. PostgreSQL XP ledger and authenticated progression read API are implemented; verification is tracked in CI.

### Run the current backend slice locally

- Linux/macOS: `bash scripts/start.sh`; Windows: `./scripts/start.ps1`.
- API: `http://localhost:8080/health/live` and `http://localhost:8080/health/ready`.
- .NET 10 tests: `bash scripts/test.sh` or `./scripts/test.ps1`.
- Isolated real PostgreSQL outage/recovery test: `bash scripts/smoke.sh`.
- [Backend CI](https://github.com/KeyserDSoze/Game.Maskyr/actions/workflows/backend.yml) records actual build, test and Docker results.

Track [features and stories](https://github.com/KeyserDSoze/Game.Maskyr/issues). Work directly on main, test first, record evidence, update issue tracking.

### Optional local login
Stop the normal local stack first, then run `bash scripts/identity.sh start` or `./scripts/identity.ps1 start`. Run `python3 scripts/local-login.py` (Windows: `py -3 scripts/local-login.py`) to exercise the real browser authorization-code + PKCE flow with the disposable test realm. See [local scripts](scripts/README.md) for accounts, ports and security boundaries. See [progression](docs/progression.md) for draft XP and unlocks.
