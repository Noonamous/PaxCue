# Drives the ordinary launcher, without --verify, on an isolated desktop: opening, a second
# launch, a killed process, restoring, signing out and a normal close.
#   dotnet build tests\LaunchDrive -c Release -o out\drive
#   powershell -File tests\Run-Drive.ps1 -App <disposable folder with Launch PaxCue.cmd> -Driver out\drive\LaunchDrive.dll -Results <folder>
# It writes preferences and a fictional show into -App and ends every PaxCue it started there.
# It refuses a folder that already has preferences.
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Driver,[Parameter(Mandatory)][string]$Results,[int]$TimeoutSeconds=400,
      [ValidateSet('Earlier','Classic','Pax')][string]$Theme='Earlier')
$ErrorActionPreference='Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'Isolated.cs')
$App=(Resolve-Path -LiteralPath $App).Path;$Driver=(Resolve-Path -LiteralPath $Driver).Path
if(Test-Path -LiteralPath (Join-Path $App 'Preferences')){throw 'Use a new disposable copy. This folder has been used.'}
New-Item -ItemType Directory -Force -Path $Results|Out-Null;$Results=(Resolve-Path -LiteralPath $Results).Path
$start=Join-Path $Results 'drive.cmd'
"@`"$env:ProgramFiles\dotnet\dotnet.exe`" `"$Driver`" %*"|Set-Content -LiteralPath $start -Encoding ASCII
$exit=[Isolated]::Run($start,"`"$App`" `"$Results`" $Theme",$TimeoutSeconds*1000)
Get-Content -LiteralPath (Join-Path $Results 'process.txt')
exit $exit
