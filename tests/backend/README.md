# Backend tests

Applications.Tests uses xUnit and WebApplicationFactory for HTTP contracts with a replaceable database probe. Five cases cover liveness independent of storage, ready/unready HTTP statuses, private connection details not in responses, and unknown routes returning 404. Run scripts/test.sh or scripts/test.ps1 with the .NET 10 SDK. Real PostgreSQL outage/recovery is exercised separately by scripts/smoke.sh and Backend CI.

Domain, Business and Infrastructures test projects will be added test-first with their first behavior. No empty test project is counted as coverage. See #30 and docs/testing.md.
