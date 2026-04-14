#Requires -RunAsAdministrator
<#
  Puts "C:\Program Files\dotnet" before "C:\Program Files (x86)\dotnet" in MACHINE Path
  so `dotnet` and Godot resolve the 64-bit SDK. Run once in an elevated PowerShell.

  Right-click PowerShell -> Run as administrator, then:
    Set-Location D:\gamedev\MOBA
    .\tools\Fix-DotnetPath-Windows.ps1
#>

$machinePath = [Environment]::GetEnvironmentVariable('Path', 'Machine')
$dotnet64 = 'C:\Program Files\dotnet'
$dotnetX86 = 'C:\Program Files (x86)\dotnet'

$parts = $machinePath -split ';' | Where-Object { $_ -and $_.Trim() -ne '' }
$rest = foreach ($p in $parts) {
    $t = $p.TrimEnd('\')
    if ($t -ne $dotnet64.TrimEnd('\') -and $t -ne $dotnetX86.TrimEnd('\')) { $p }
}
$newMachine = ($dotnet64 + ';' + $dotnetX86 + ';' + ($rest -join ';')).TrimEnd(';')

[Environment]::SetEnvironmentVariable('Path', $newMachine, 'Machine')
[Environment]::SetEnvironmentVariable('DOTNET_ROOT', $dotnet64, 'Machine')

Write-Host 'Machine Path updated: 64-bit dotnet is now before 32-bit.'
Write-Host 'DOTNET_ROOT (Machine) set to:' $dotnet64
Write-Host 'Sign out or reboot, then run: where dotnet'
Write-Host 'First line should be' $dotnet64'\dotnet.exe'
