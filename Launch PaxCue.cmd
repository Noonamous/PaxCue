@echo off
setlocal EnableExtensions DisableDelayedExpansion
if not exist "%~dp0Release\PaxCue.dll" goto incomplete
if not exist "%~dp0Release\Studio.Core.dll" goto incomplete
if not exist "%~dp0Release\PaxCue.runtimeconfig.json" goto incomplete
if not exist "%~dp0Release\PaxCue.deps.json" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.dll" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.runtimeconfig.json" goto incomplete
if not exist "%~dp0Release\PaxCue.Worker.deps.json" goto incomplete
set "DOTNET_ROOT_X64=%ProgramW6432%\dotnet"
if not defined ProgramW6432 set "DOTNET_ROOT_X64=%ProgramFiles%\dotnet"
if not exist "%DOTNET_ROOT_X64%\dotnet.exe" goto runtime
set "runtimeOK="
for /d %%D in ("%DOTNET_ROOT_X64%\shared\Microsoft.WindowsDesktop.App\10.0.*") do if exist "%%~fD\PresentationFramework.dll" if exist "%DOTNET_ROOT_X64%\shared\Microsoft.NETCore.App\%%~nxD\coreclr.dll" set "runtimeOK=yes"
if not defined runtimeOK goto runtime
set "DOTNET_ROLL_FORWARD=LatestPatch"
if /i "%~1"=="--verify" goto verify
cd /d "%~dp0Release" || exit /b 2
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; $p=New-Object System.Diagnostics.ProcessStartInfo; $p.FileName=Join-Path $env:DOTNET_ROOT_X64 'dotnet.exe'; $p.Arguments=([string][char]34)+(Join-Path (Get-Location).Path 'PaxCue.dll')+[char]34; $p.WorkingDirectory=(Get-Location).Path; $p.UseShellExecute=$false; $p.CreateNoWindow=$true; [void][System.Diagnostics.Process]::Start($p)"
exit /b %errorlevel%
:verify
cd /d "%~dp0Release" || exit /b 2
"%DOTNET_ROOT_X64%\dotnet.exe" "%~dp0Release\PaxCue.dll" %*
exit /b %errorlevel%
:incomplete
echo The preview is incomplete. Extract the entire ZIP into a new writable folder.
if /i not "%~1"=="--verify" pause
exit /b 2
:runtime
echo PaxCue needs the Microsoft .NET 10 Desktop Runtime for Windows x64.
echo Install the latest 10.0.x Desktop Runtime in its standard location and try again.
echo https://dotnet.microsoft.com/download/dotnet/10.0
if /i not "%~1"=="--verify" pause
exit /b 3
