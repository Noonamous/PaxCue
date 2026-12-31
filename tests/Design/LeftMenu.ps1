#Requires -Version 7.2
# Explicit opt-in only. No desktop switch, SendInput, mouse control or global hotkeys.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Results,
    [switch]$Classic,
    [Parameter(Mandatory)][switch]$ShowOnIdleLeftMonitor
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows -or !$ShowOnIdleLeftMonitor){throw 'Select the optional visible left-monitor check on Windows.'}
$App=(Resolve-Path -LiteralPath $App).Path
& (Join-Path $PSScriptRoot '..\Check-Portable.ps1') -PackageRoot $App
$binary=if($Classic){'PaxCue.Classic.dll'}else{'PaxCue.dll'}
if(![Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$App\Release\$binary")).Contains('VerifyLeftMenu')){
    throw 'Expected the left monitor check in this exact candidate.'
}
$Results=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Results)
if((Test-Path -LiteralPath $Results) -or $Results -notmatch '^[A-Za-z]:\\' -or $Results -match '[%!"&|<>^]'){
    throw 'Use a new test folder on a local drive.'
}
$profile=Join-Path $Results 'Disposable'
[void][IO.Directory]::CreateDirectory((Join-Path $profile 'Release'))
$payload=@('Launch PaxCue.cmd')+@(Get-ChildItem -LiteralPath (Join-Path $App 'Release') -File|ForEach-Object {'Release\'+$_.Name})
foreach($item in $payload){
    $from=Join-Path $App $item
    $to=Join-Path $profile $item
    [IO.File]::Copy($from,$to)
    if((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash){throw 'Test copy differs'}
}
$id=[Guid]::NewGuid().ToString('N')
$theme=if($Classic){' --classic'}else{''}
$test=Start-Process -FilePath (Join-Path $profile 'Launch PaxCue.cmd') -WorkingDirectory $profile -WindowStyle Hidden -PassThru -Wait -ArgumentList "--verify --evidence-id=$id --menu-left --seen$theme"
$evidence=Join-Path $profile "Release\rehearsal-$id"
if(!(Test-Path -LiteralPath (Join-Path $evidence 'quick.txt'))){throw "No left-monitor result. Exit $($test.ExitCode)"}
Get-ChildItem -LiteralPath $evidence -File|Where-Object {$_.Name -in 'quick.txt','left-menu.txt','keyboard-slide-menu.png','keyboard-appearance-menu.png'}|
    Copy-Item -Destination $Results
$report=Get-Content -LiteralPath (Join-Path $Results 'quick.txt') -Raw
if($test.ExitCode -or $report -notmatch '^PASS Menu, Down, Right, Left and Escape'){throw "Visible check incomplete. $report"}
$report
