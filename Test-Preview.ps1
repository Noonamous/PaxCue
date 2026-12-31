#Requires -Version 7.2
[CmdletBinding(DefaultParameterSetName='Package')]
param(
 [Parameter(Mandatory,ParameterSetName='Managed')][switch]$ManagedOnly,
 [Parameter(Mandatory,ParameterSetName='Package')][string]$PackageRoot,
 [Parameter(ParameterSetName='Package')][switch]$Media
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if($ManagedOnly){
 $root=Join-Path $PSScriptRoot ('out\test-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path "$root\Release"|Out-Null
 Copy-Item -LiteralPath "$PSScriptRoot\Launch PaxCue.cmd" -Destination $root
 foreach($file in 'PaxCue.dll','PaxCue.Classic.dll','Studio.Core.dll','PaxCue.deps.json','PaxCue.runtimeconfig.json','PaxCue.Worker.dll','PaxCue.Worker.deps.json','PaxCue.Worker.runtimeconfig.json'){
  Copy-Item -LiteralPath "$PSScriptRoot\out\publish\$file" -Destination "$root\Release"
 }
}else{
 $root=(Resolve-Path -LiteralPath $PackageRoot).Path
 & (Join-Path $PSScriptRoot 'tests\Check-Portable.ps1') -PackageRoot $root
 if(!(Test-Path -LiteralPath "$root\SHA256SUMS.txt")){throw 'Use an extracted preview.'}
 foreach($entry in 'Preferences','Recovery','TestAssets','ImportedMedia','Scripture','Team'){
  if(Test-Path -LiteralPath "$root\$entry"){throw 'Use a fresh disposable extraction.'}
 }
}
function Assert-Payload {
 if($ManagedOnly){return}
 foreach($line in Get-Content -LiteralPath "$root\SHA256SUMS.txt"){
  if($line -notmatch '^[A-Fa-f0-9]{64}  [A-Za-z0-9_ ./-]+$' -or $line.Contains('..') -or $line.Substring(66).StartsWith('/')){throw 'Invalid manifest'}
  if((Get-FileHash -LiteralPath (Join-Path $root $line.Substring(66))).Hash -ne $line.Substring(0,64)){throw 'Changed payload'}
 }
}
Assert-Payload
$launcher=Join-Path $root 'Launch PaxCue.cmd'
$bin=Join-Path $root 'Release'
$profile=[guid]::NewGuid().ToString('N')
function Invoke-Check([ValidateSet('launch-create','launch-return','arrangements','pdf-pages','clip-ui','effect-error','recording')]$Mode){
 $id=[guid]::NewGuid().ToString('N')
 $file="$bin\rehearsal-$id\quick.txt"
 if(Test-Path -LiteralPath $file){throw 'Occupied test scope'}
 $arguments="--verify --$Mode --evidence-id=$id"
 if($Mode -like 'launch-*'){$arguments+=" --launch-id=$profile"}
 $p=Start-Process -FilePath $launcher -WorkingDirectory $root -WindowStyle Hidden -PassThru -Wait -ArgumentList $arguments
 if(!(Test-Path -LiteralPath $file)){throw "$Mode produced no result. Exit $($p.ExitCode)"}
 $result=Get-Content -Raw -LiteralPath $file
 if($p.ExitCode -or $result -match 'UNVERIFIED|not exercised'){throw "$Mode failed. $result"}
 Write-Host $result
 return $result
}
if((Invoke-Check arrangements) -notmatch "PASS: toggle"){throw "Arrangement check failed"}
$a=Invoke-Check launch-create
$b=Invoke-Check launch-return
$disk=(Get-FileHash -LiteralPath "$bin\operator-rehearsal-$profile\rehearsal.presenter.json").Hash
if(!$a.Contains($disk) -or !$b.Contains($disk) -or $a -notmatch '22 cues' -or $b -notmatch '22 exact occurrences' -or [regex]::Match($a,'Process \d+').Value -eq [regex]::Match($b,'Process \d+').Value){throw 'Cross-process recovery evidence incomplete'}
if(!$ManagedOnly){
 if((Invoke-Check pdf-pages) -notmatch 'Windows.Data.Pdf verified with three distinct ordered pages'){throw 'Windows PDF integration missing'}
 if($Media){
  & python -I "$PSScriptRoot\tests\make-fixtures.py" "$root\TestAssets"
  if($LASTEXITCODE){throw 'Fixture creation failed'}
  & python -I "$PSScriptRoot\tests\worker-protocols.py" "$root\Release"
  if($LASTEXITCODE){throw 'Worker verification failed'}
  if((Invoke-Check recording) -notmatch '720p H.264 encoding/decoding verified'){throw 'Recording workflow failed'}
  if((Invoke-Check clip-ui) -notmatch 'AVI video opened'){throw 'Decoder missing'}
  if((Invoke-Check effect-error) -notmatch 'failed effect released its slot'){throw 'Audio recovery failed'}
 }
}
$original=$env:ProgramW6432
try{
 $env:ProgramW6432=Join-Path $bin "missing-$profile"
 $guard="$bin\operator-rehearsal-$profile\guard.txt"
 $p=Start-Process -FilePath $launcher -WorkingDirectory $root -WindowStyle Hidden -PassThru -Wait -ArgumentList "--verify --launch-return --launch-id=$profile --evidence-id=$([guid]::NewGuid().ToString('N'))" -RedirectStandardOutput $guard
 if($p.ExitCode -ne 3 -or !(Select-String -LiteralPath $guard -SimpleMatch '.NET 10 Desktop Runtime') -or !(Select-String -LiteralPath $guard -SimpleMatch '10.0.16')){throw 'Missing runtime check failed'}
 'Simulated missing runtime returned exit 3 and .NET 10 Desktop guidance.'
}finally{$env:ProgramW6432=$original}
Assert-Payload
'Focused rehearsal passed.'
