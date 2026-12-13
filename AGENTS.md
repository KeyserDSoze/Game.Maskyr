# Maskyr development rules

- Work directly on main, never force push. Read adr/ and docs/ before significant changes. Check current issues and latest main before editing. English identifiers, code, documentation and GitHub issues; game content in Italian and English.
- Every change belongs to a feature, story or task. Open issues before implementation; reference issue IDs in commits; maintain parent/child links and progress; record blockers, red/green test evidence and commit SHAs. Close only with verified green checks and acceptance evidence. Use native sub-issues when available; otherwise bidirectional issue links and task lists.
- DDD, inspired by Rystem.CommunicationServices: Domains has no application or infrastructure dependency; Business orchestrates domain rules and ports; Infrastructures implements ports; Applications hosts REST. Backend targets net10.0. Unity uses its supported runtime and assembly definitions, not net10.0.
- TDD: Red -> Green -> Refactor. Unit, integration, contract, multiplayer E2E and Unity EditMode/PlayMode tests. No invented results. Visual and audio review and performance capture are release gates, not substitutes for automated tests.
- Server authoritative for match state, ability effects, score, XP and unlocks. Never leak hidden NPC/player classification in remote client data; evaluate timing and traffic side channels.
- Modular, versioned game modes, skills and content catalogs. No hardcoded localized strings; en and it coverage from day one. Avoid premature distributed services.
- Original/licensed art and audio; license inventory and Git LFS policy. Never commit secrets, generated Unity Library/Temp or build outputs. No production defaults or local test identity outside development.
- Every feature must work in local development without paid/cloud dependencies, with deterministic test data and scripts/. Document any Unity editor/license requirement.
