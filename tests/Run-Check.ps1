# Runs verification modes through the packaged launcher on an isolated desktop.
#   powershell -File tests\Run-Check.ps1 -App <folder with Launch PaxCue.cmd> -Modes tests,recovery [-Results <folder>]
# Use a disposable copy. Results, screenshots and timings stay inside that copy or -Results.
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Modes,[string]$Results,[int]$TimeoutSeconds=300,[string]$Extra='')
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
Add-Type -Path (Join-Path $PSScriptRoot 'Isolated.cs')
$App=(Resolve-Path -LiteralPath $App).Path
if($Results){New-Item -ItemType Directory -Force -Path $Results|Out-Null}
$failed=0
foreach($mode in $Modes.Split(',')){
 $id=[guid]::NewGuid().ToString('N')
 $clock=[Diagnostics.Stopwatch]::StartNew()
 $exit=[Isolated]::Run((Join-Path $App 'Launch PaxCue.cmd'),"--verify --$mode --evidence-id=$id $Extra",$TimeoutSeconds*1000)
 $folder=Join-Path $App "Release\rehearsal-$id"
 $text='no result file'
 foreach($name in 'quick.txt','benchmark.txt'){if(Test-Path -LiteralPath "$folder\$name"){$text=Get-Content -Raw -LiteralPath "$folder\$name"}}
 $verdict=if($exit -eq 0 -and $text -ne 'no result file'){'PASS'}else{$failed++;'FAIL'}
 "[$verdict] $mode  exit $exit  $([math]::Round($clock.Elapsed.TotalSeconds,1)) s"
 if($Results){
  $kept=Join-Path $Results $mode
  if(Test-Path -LiteralPath $kept){Remove-Item -LiteralPath $kept -Recurse -Force}
  if(Test-Path -LiteralPath $folder){Copy-Item -LiteralPath $folder -Destination $kept -Recurse -Force}
  "[$verdict] $mode exit $exit`r`n$text"|Set-Content -LiteralPath (Join-Path $Results "$mode.txt") -Encoding UTF8
 }
 if($text.Length -gt 1500){$text.Substring(0,1500)+' ...'}else{$text}
}
if($failed){exit 1}
