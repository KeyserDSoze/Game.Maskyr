# ADR 0001 — Unity and .NET 10 modular foundation

Status: accepted for kickoff; detailed package, renderer and transport selections pending benchmarks.

Use Unity client and Unity dedicated server for first slice to share navigation, physics and gameplay assets. Use .NET 10 for backend control plane and PostgreSQL for persistent data. DDD modular monolith based on Rystem.CommunicationServices layout. Protocol boundary separates simulation from control plane and permits future standalone .NET or Rust game server if profiling justifies migration. Do not require Unity to target net10.0. Local Docker Compose for services, native editor/client on host; headless Unity server container after licensed build. TDD, main only, linked GitHub issues, Italian and English from first player-facing feature.

Alternatives: Rust simulation immediately (higher integration cost); all-in-one Unity application (persistence/auth coupling); microservices immediately (unnecessary operational complexity). Revisit after vertical slice metrics. See issues #1, #3, #10, #12 and #16.
