#Requires -RunAsAdministrator
# One-time setup: block inbound traffic for the stable Maskyr launch path so Windows never asks again.
# The game only makes outbound/loopback connections; its Unreal Trace control socket (0.0.0.0:1985) is not needed.
# -Lan also lets PCs of the same private network reach the server ports, for start-maskyr.ps1 -Lan.
# Running without it removes that permission again.
param([switch]$Lan)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$current=Join-Path $root 'dist\current'
New-Item $current -ItemType Directory -Force | Out-Null
$programs=@(
    (Join-Path $current 'Windows\Maskyr.exe'),
    (Join-Path $current 'Windows\Maskyr\Binaries\Win64\Maskyr.exe')
)
foreach($program in $programs){
    $name='Maskyr local build - block inbound ('+(Split-Path $program -Leaf)+' '+(($program -replace '[^A-Za-z0-9]','')[-24..-1] -join '')+')'
    Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -DisplayName $name -Direction Inbound -Action Block -Program $program -Profile Any | Out-Null
    Write-Output "Firewall rule ready: $program"
}
$friends='Maskyr local server - allow friends'
Get-NetFirewallRule -DisplayName $friends -ErrorAction SilentlyContinue | Remove-NetFirewallRule
if($Lan){
    $api=if($env:MASKYR_API_PORT){$env:MASKYR_API_PORT}else{'8080'}
    New-NetFirewallRule -DisplayName $friends -Direction Inbound -Action Allow -Protocol TCP -LocalPort $api,'8099' `
        -Profile Private -RemoteAddress LocalSubnet | Out-Null
    Write-Output "Friends on this private network can reach ports $api and 8099."
}
