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

Project kickoff only: architecture and backlog are being established. No claim of a playable build, successful tests, or working Docker stack yet.

Track [features and stories](https://github.com/KeyserDSoze/Game.Maskyr/issues). Work directly on main, test first, record evidence, update issue tracking.
