#Requires -Version 7.2
param([switch]$ManagedOnly, [string]$DotnetRoot = (Join-Path $env:ProgramW6432 'dotnet'))
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64'){throw 'Use x64 PowerShell 7 on x64 Windows.'}
$root=$PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$out=Join-Path $root 'out'
$nuget=Join-Path $out 'empty-feed'
$build=Join-Path $out 'publish'
$exe=Join-Path (Resolve-Path -LiteralPath $DotnetRoot).Path 'dotnet.exe'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
Set-Location -LiteralPath $root
if(!(Test-Path -LiteralPath $exe)){throw 'Install the x64 .NET SDK in the standard location.'}
if(Test-Path -LiteralPath $out){throw 'Use a fresh checkout. Existing output is never overwritten.'}
foreach($name in 'PaxCue','Studio.Core','Worker'){
 foreach($part in 'obj','bin'){if(Test-Path -LiteralPath "$root\$name\$part"){throw 'Build from a fresh source checkout.'}}
}
New-Item -ItemType Directory -Path $out,$nuget|Out-Null
$worker=Join-Path $root 'Worker\PaxCue.Worker.csproj'
& $exe restore $worker --source $nuget -p:NuGetAudit=false
if($LASTEXITCODE){throw 'Worker restore failed'}
& $exe publish $worker -c Release --no-restore --self-contained false -p:NuGetAudit=false -o $build
if($LASTEXITCODE){throw 'Worker publish failed'}
$project=Join-Path $root 'PaxCue\PaxCue.csproj'
& $exe restore $project -p:RuntimeIdentifier=win-x64 -p:SelfContained=false --source $nuget -p:NuGetAudit=false
if($LASTEXITCODE){throw 'Offline restore failed. Install the .NET 10 Windows desktop targeting packs and x64 host pack.'}
& $exe publish $project -c Release -r win-x64 --no-restore --self-contained false -p:NuGetAudit=false -o $build
if($LASTEXITCODE){throw 'Windows publish failed.'}
if(!$ManagedOnly){ & "$root\New-Portable.ps1" -DotnetRoot (Split-Path -Parent $exe) }
