#Requires -Version 7.2
# Example: .\tests\Design\SetupActivation.ps1 -App 'C:\Review\PaxCue' -Results 'C:\Review\Setup-01'
# Each scenario starts a separate copy of the no-argument portable launcher on a
# private desktop. Only the newly created copy receives test preferences.
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Results,
    [ValidateSet('Classic','Pax','Language','Combined','Unchanged','New','Import','Chart','Skip','Close','PaxSkip','PaxClose','Retry')]
    [string[]]$Cases=@('Classic','Pax','Language','Combined','Unchanged','New','Import','Chart','Skip','Close','PaxSkip','PaxClose','Retry')
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows -or ![Environment]::Is64BitProcess){throw 'Use x64 PowerShell on Windows.'}
$App=(Resolve-Path -LiteralPath $App).Path
$Results=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Results)
$native=Join-Path $PSScriptRoot 'Native.ps1'
foreach($path in $Results,$native,$PSHOME){
    if($path -notmatch '^[a-zA-Z]:\\' -or $path -match '[%!"&|<>^\r\n]'){throw 'Use local paths without shell metacharacters.'}
}
if(Test-Path -LiteralPath $Results){throw 'Use a new results folder for every run.'}
if(!$Cases -or @($Cases|Sort-Object -Unique).Count -ne $Cases.Count){throw 'Specify each case at most once.'}
if(!('Isolated' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot '..\Isolated.cs')}
$files=@('Launch PaxCue.cmd','Release\PaxCue.dll','Release\PaxCue.Classic.dll','Release\Studio.Core.dll',
    'Release\PaxCue.deps.json','Release\PaxCue.runtimeconfig.json','Release\PaxCue.Worker.dll',
    'Release\PaxCue.Worker.runtimeconfig.json','Release\PaxCue.Worker.deps.json')
foreach($case in $Cases){
    $folder=Join-Path $Results $case
    $copy=Join-Path $folder 'Setup activation'
    [IO.Directory]::CreateDirectory((Join-Path $copy 'Release'))|Out-Null
    foreach($file in $files){
        $source=Join-Path $App $file
        $target=Join-Path $copy $file
        [IO.File]::Copy($source,$target)
        if((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $source).Hash){throw "Copy mismatch in $file"}
    }
    $arguments='-NonInteractive -NoProfile -NoLogo -STA -File "'+$native+'" -App "'+$copy+'" -Results "'+$folder+'" -SetupActivation '+$case
    $exitCode=[Isolated]::Run((Join-Path $PSHOME 'pwsh.exe'),$arguments,120000)
    $log=Join-Path $folder 'native.txt'
    if($exitCode -ne 0 -or !(Test-Path -LiteralPath $log) -or (Get-Content -LiteralPath $log -Tail 1) -ne 'ALL PASS'){
        if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 12}
        throw "Failed $case (exit $exitCode). Inspect $folder"
    }
    "PASS  $case" | Tee-Object -FilePath (Join-Path $Results 'setup-activation.txt') -Append
}
