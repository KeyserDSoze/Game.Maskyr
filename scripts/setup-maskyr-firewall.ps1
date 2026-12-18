#Requires -RunAsAdministrator
# One-time setup: block inbound traffic for the stable Maskyr launch path so Windows never asks again.
# The game only makes outbound/loopback connections; its Unreal Trace control socket (0.0.0.0:1985) is not needed.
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
