@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "ERRORLEVEL="
set "PAXCUE_MODE=desk"
if /i "%~1"=="--verify" set "PAXCUE_MODE=verify"
if /i "%~1"=="--check-runtime" set "PAXCUE_MODE=runtime"
if "%PAXCUE_MODE%"=="runtime" goto inventory
if not exist "%~dp0Release\PaxCue.dll" goto incomplete
if not exist "%~dp0Release\PaxCue.Classic.dll" goto incomplete
if not exist "%~dp0Release\Studio.Core.dll" goto incomplete
if not exist "%~dp0Release\PaxCue.runtimeconfig.json" goto incomplete
if not exist "%~dp0Release\PaxCue.deps.json" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.dll" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.runtimeconfig.json" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.deps.json" goto incomplete
cd /d "%~dp0Release" || exit /b 2
:inventory
set "DOTNET_ROOT_X64=%ProgramW6432%\dotnet"
if not defined ProgramW6432 set "DOTNET_ROOT_X64=%ProgramFiles%\dotnet"
if not exist "%DOTNET_ROOT_X64%\dotnet.exe" goto runtime
set "DOTNET_ROLL_FORWARD=LatestPatch"
set "DOTNET_ROLL_FORWARD_TO_PRERELEASE=0"
set "DOTNET_ROLL_FORWARD_ON_NO_CANDIDATE_FX="
rem Check installed files before starting dotnet, including on the verification path.
rem Do not search PATH, invoke a runtime for discovery, or download an installer.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command ^
 "$ErrorActionPreference='Stop'; $root=$env:DOTNET_ROOT_X64; $minimum=[version]'10.0.16';" ^
 "function Test-Amd64Image([string]$path) {" ^
 "  $r=[IO.BinaryReader]::new([IO.File]::OpenRead($path)); try {" ^
 "    if ($r.ReadUInt16() -ne 0x5a4d) {return $false}; $r.BaseStream.Position=60;" ^
 "    $offset=$r.ReadUInt32(); $r.BaseStream.Position=$offset;" ^
 "    return ($r.ReadUInt32() -eq 0x4550 -and $r.ReadUInt16() -eq 0x8664)" ^
 "  } finally {$r.Dispose()}" ^
 "}; function Get-StablePatch([string]$group) {" ^
 "  $versions=Get-ChildItem -LiteralPath (Join-Path $root ('shared\'+$group)) -Directory |" ^
 "    Where-Object {$_.Name -cmatch '^10\.0\.(0|[1-9][0-9]*)$'} | ForEach-Object {[version]$_.Name};" ^
 "  return ($versions | Sort-Object -Descending | Select-Object -First 1)" ^
 "}; function Test-Framework([version]$v,[string]$group,[string]$native,[string]$managed) {" ^
 "  $dir=Join-Path $root ('shared\'+$group+'\'+$v.ToString());" ^
 "  $stamp=[IO.File]::ReadAllLines((Join-Path $dir '.version'));" ^
 "  if (!$stamp.Length -or $stamp[-1].Trim() -cne $v.ToString()) {return $false};" ^
 "  if (!(Test-Amd64Image (Join-Path $dir $native))) {return $false};" ^
 "  $product=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $dir $managed)).ProductVersion;" ^
 "  return ($product -cmatch ('^'+[regex]::Escape($v.ToString())+'($|\+|-servicing\.)'))" ^
 "}; function Test-DesktopInstall {" ^
 "  if (!(Test-Amd64Image (Join-Path $root 'dotnet.exe'))) {return $false};" ^
 "  $desktop=Get-StablePatch 'Microsoft.WindowsDesktop.App'; $core=Get-StablePatch 'Microsoft.NETCore.App';" ^
 "  if (!$desktop -or !$core -or $desktop -lt $minimum -or $core -lt $desktop) {return $false};" ^
 "  if (!(Test-Framework $desktop 'Microsoft.WindowsDesktop.App' 'wpfgfx_cor3.dll' 'PresentationFramework.dll')) {return $false};" ^
 "  foreach ($v in @($desktop,$core) | Select-Object -Unique) {" ^
 "    if (!(Test-Framework $v 'Microsoft.NETCore.App' 'coreclr.dll' 'System.Private.CoreLib.dll')) {return $false}" ^
 "  }; return $true" ^
 "}; try {if (!(Test-DesktopInstall)) {exit 3}} catch {exit 3};" ^
 "if ($env:PAXCUE_MODE -ne 'desk') {exit 0};" ^
 "$p=New-Object System.Diagnostics.ProcessStartInfo; $p.FileName=Join-Path $root 'dotnet.exe';" ^
 "$p.Arguments=([string][char]34)+(Join-Path (Get-Location).Path 'PaxCue.dll')+[char]34;" ^
 "$p.WorkingDirectory=(Get-Location).Path; $p.UseShellExecute=$false; $p.CreateNoWindow=$true;" ^
 "[void][System.Diagnostics.Process]::Start($p)"
if "%errorlevel%"=="3" goto runtime
if not "%errorlevel%"=="0" goto failed
if "%PAXCUE_MODE%"=="desk" exit /b 0
if "%PAXCUE_MODE%"=="runtime" exit /b 0
"%DOTNET_ROOT_X64%\dotnet.exe" "%~dp0Release\PaxCue.dll" %*
exit /b %errorlevel%
:incomplete
echo The preview is incomplete. Extract the entire ZIP into a new writable folder.
if "%PAXCUE_MODE%"=="desk" pause
exit /b 2
:runtime
echo PaxCue needs the official Microsoft .NET 10 Desktop Runtime for Windows x64.
echo Use stable 10.0.16 or a newer supported 10.0 patch with matching Core and Desktop files.
echo Install or repair the x64 Desktop Runtime in its standard location, then reopen PaxCue.
echo https://dotnet.microsoft.com/download/dotnet/10.0
if "%PAXCUE_MODE%"=="desk" pause
exit /b 3
:failed
echo PaxCue could not start. Check Windows PowerShell and your organization's app policy.
if "%PAXCUE_MODE%"=="desk" pause
exit /b 1
