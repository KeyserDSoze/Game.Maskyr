$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet test tests/backend/Domains.Tests/Domains.Tests.csproj -c Release --logger trx --results-directory (Join-Path (Get-Location) 'TestResults/Domains')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet test tests/backend/Applications.Tests/Applications.Tests.csproj -c Release --filter 'Category!=Postgres' --logger trx --results-directory (Join-Path (Get-Location) 'TestResults/Applications')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally { Pop-Location }
