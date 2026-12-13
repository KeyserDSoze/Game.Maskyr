# Local development

Current bootstrap: PostgreSQL only. The API, local OIDC provider and Unity server are not implemented or containerized yet. Docker Compose v2 required. Run from repository root:

```sh
bash scripts/start.sh
bash scripts/status.sh
bash scripts/stop.sh
```

Windows PowerShell equivalents: `./scripts/start.ps1`, `./scripts/status.ps1`, `./scripts/stop.ps1`. Data persists on stop. Default local database binds to 127.0.0.1:5432; credentials in compose are development-only, never reuse in production. Set MASKYR_DB_PASSWORD and MASKYR_DB_PORT in the environment to override. Use the same values for all commands. Docker must be running. Do not expose the port publicly. No destructive reset command is provided yet.

The full local stack, migrations, isolated test database and scripts/test commands are tracked in #11, #12 and #30. Unity editor/client run on host; the headless server needs a licensed Unity build. No local stack execution has been verified at kickoff.
