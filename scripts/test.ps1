$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet test Game.Maskyr.slnx -c Release --filter 'Category!=Postgres' --logger trx --results-directory (Join-Path (Get-Location) 'TestResults')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally { Pop-Location }
