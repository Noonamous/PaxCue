#Requires -Version 7.2
<#
    .\tests\Design-Rehearsal.ps1 -App 'D:\path\portable' -Results 'D:\path\new-checks'
    Add -Modes 'full,arrangements,keyboard,ui' to run the corresponding built-in checks.
    Use -CheckGroupColors with design-desk to assert source RGB in all 21 sampled controls.
    Use -Themes to test a stored workspace across native appearance changes and restarts.
    Pass -Assets for full checks requiring local .pro, .proBundle, .proPlaylist, .pptx,
    previous workspace and Charts fixtures. Test-only files stay in Disposable\TestAssets.
    Pass -EncoderBin with a separate, reviewed FFmpeg fixture folder for synthetic transport tests.
    This only sets the rehearsal process path. Nothing is copied into the package or profile.
    Use -Classic to run the built-in --verify modes through the original operator interface.
    Only launcher binaries and known synthetic fixtures enter the disposable profile.
    The native pass drives the no-argument launcher on its own desktop.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Results,
    [string[]]$Modes=@('design-desk','native'),
    [ValidateRange(30,7200)][int]$TimeoutSeconds=900,
    [string]$Charts,
    [string]$Assets,
    [switch]$LayoutAudit,
    [switch]$CheckGroupColors,
    [switch]$Themes,
    [string]$EncoderBin,
    [switch]$Classic
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows -or ![Environment]::Is64BitProcess){throw 'Use x64 PowerShell on Windows.'}
if(!('Isolated' -as [type])) {Add-Type -Path (Join-Path $PSScriptRoot 'Isolated.cs')}

# Reject typos before they can silently fall through to a different verification mode.
$known='full,theme-parity,design-desk,slide-desk,menu-keys,menu-commands,chart-privacy,appearance,operator-settings,native,native-encoder,native-controller,native-menu,native-headings,launch-create,launch-return,tests,bench,guard,mixed-audio,process-loopback,recording,long-recording,sustained,sustained-live,live-video,workspace,input-ui,keyboard,timing-ui,migration,welcome,stage-ui,capture-ui,stream-setup,destinations,controller-service,timer-ui,draft-ui,ui,clip-ui,access,operator-workflows,playback,media-check,effect-error,transfers,pdf-pages,arrangements,identity,charts,performance,screens,paint,light-desk,light-motion,living,alive,wall,frame,service,interruption,recovery,rundown,continuity'.Split(',')
$steps=@(($Modes -join ',').Split(',') | ForEach-Object {$_.Trim().ToLowerInvariant()})
foreach($step in $steps){if($step -notin $known){throw "Unknown rehearsal mode $step"}}
if($Classic -and ($Themes -or $CheckGroupColors -or 'slide-desk' -in $steps)){throw 'Request the Pax slide-desk, Pax color or cross-theme checks on a separate verification run.'}
if($Themes){
    if('design-desk' -notin $steps){$steps=@('design-desk')+$steps}
    $steps+='themes'
}
if($CheckGroupColors -and 'design-desk' -notin $steps){throw 'Include design-desk to check group colors.'}
if(($steps|Select-Object -Unique|Measure-Object).Count -ne $steps.Length){throw 'Choose each mode at most once.'}
if('launch-return' -in $steps -and ('launch-create' -notin $steps -or $steps.IndexOf('launch-return') -lt $steps.IndexOf('launch-create'))){
    throw 'Run launch-create before launch-return in the same call.'
}
$App=(Resolve-Path -LiteralPath $App).Path
$files=@('Launch PaxCue.cmd','Release\PaxCue.dll','Release\Studio.Core.dll','Release\PaxCue.deps.json','Release\PaxCue.runtimeconfig.json',
    'Release\PaxCue.Worker.dll','Release\PaxCue.Worker.runtimeconfig.json','Release\PaxCue.Worker.deps.json')
if($Themes -or $Classic -or (Test-Path -LiteralPath (Join-Path $App 'Release\PaxCue.Classic.dll'))){$files+='Release\PaxCue.Classic.dll'}
foreach($file in $files){if(!(Test-Path -LiteralPath (Join-Path $App $file) -PathType Leaf)){throw "Missing portable file $file"}}
$Results=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Results)
if($Results -notmatch '^[a-zA-Z]:\\' -or $Results -match '[%!"&|<>^]'){throw 'Use a local results path without shell metacharacters.'}
if(Test-Path -LiteralPath $Results){throw 'Use a new results folder for each rehearsal.'}
[IO.Directory]::CreateDirectory($Results)|Out-Null
$work=Join-Path $Results 'Disposable'
[IO.Directory]::CreateDirectory((Join-Path $work 'Release'))|Out-Null
foreach($file in $files){
    $source=Join-Path $App $file
    $target=Join-Path $work $file
    [IO.File]::Copy($source,$target)
    if((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $source).Hash){throw "Copy mismatch in $file"}
}
if($EncoderBin){
    $external=(Resolve-Path -LiteralPath $EncoderBin).Path
    if($external -notmatch '^[a-zA-Z]:\\' -or $external.Contains(';') -or
       $external.StartsWith($App.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -or
       $external.Equals($App,[StringComparison]::OrdinalIgnoreCase)){
        throw 'Use a separate, fixed local folder of reviewed fixtures.'
    }
    $expected=[ordered]@{
        'ffmpeg.exe'='ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07'
        'ffprobe.exe'='DF0199F606FAA88E9AD192732A7C3987ACFB647663534C297772E17730611A08'
    }
    $receipt=foreach($entry in $expected.GetEnumerator()){
        $file=Get-Item -LiteralPath (Join-Path $external $entry.Key)
        if(($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
           (Get-FileHash -LiteralPath $file.FullName).Hash -ne $entry.Value){throw "Unreviewed fixture $($entry.Key)"}
        [pscustomobject]@{File=$entry.Key;SHA256=$entry.Value;Source='External fixture'}
    }
    $receipt|Export-Csv -LiteralPath (Join-Path $Results 'encoder.tsv') -Delimiter ([char]9) -Encoding utf8NoBOM
}
if($steps|Where-Object {$_ -in 'full','appearance','ui','operator-workflows','playback','media-check','effect-error','clip-ui','recording','sustained','sustained-live','process-loopback','screens','service','interruption','guard','transfers','rundown'}){
    & python -I (Join-Path $PSScriptRoot 'make-fixtures.py') (Join-Path $work 'TestAssets')
    if($LASTEXITCODE){throw 'Could not create the silent and synthetic local fixtures.'}
}
$assetsNeeded='Soundcheck.pro','Soundcheck-2.proBundle','Offline-Soundcheck.proPlaylist','sample.pptx','previous.presenter.json'
$chartsNeeded='Harbor Lights','Switchback','Letterpress','Single Font','Cedar Road','Damaged','Password Required','Picture Only',
    'Lantern packed','Lantern aes128','Lantern aes256','Lantern rc4','Lantern damaged-index'
if(!$Assets -and 'full' -in $steps){
    $bundled=Join-Path $App 'TestAssets'
    if(Test-Path -LiteralPath $bundled -PathType Container){$Assets=$bundled}
}
if($Assets){
    if($Assets -match '^\\'){throw 'Use a local fixture folder.'}
    $sourceDir=(Resolve-Path -LiteralPath $Assets).Path
    if($sourceDir -notmatch '^[a-zA-Z]:\\' -or !(Test-Path -LiteralPath $sourceDir -PathType Container)){throw 'Use a local fixture folder.'}
    $assetsDir=Join-Path $work 'TestAssets'
    [IO.Directory]::CreateDirectory($assetsDir)|Out-Null
    foreach($name in $assetsNeeded){
        $file=Join-Path $sourceDir $name
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){throw "Missing synthetic fixture $name in $sourceDir"}
        $asset=Get-Item -LiteralPath $file
        if(($asset.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $asset.Length -le 0){throw "Invalid synthetic fixture $name"}
        $copy=Join-Path $assetsDir $name
        [IO.File]::Copy($file,$copy)
        if((Get-FileHash -LiteralPath $copy).Hash -ne (Get-FileHash -LiteralPath $file).Hash){throw "Fixture copy mismatch $name"}
    }
    if(!$Charts -and (Test-Path -LiteralPath (Join-Path $sourceDir 'Charts') -PathType Container)){$Charts=Join-Path $sourceDir 'Charts'}
}
if($Charts){
    if($Charts -match '^\\'){throw 'Use a local Charts folder.'}
    $chartsPath=(Resolve-Path -LiteralPath $Charts).Path
    if($chartsPath -notmatch '^[a-zA-Z]:\\' -or !(Test-Path -LiteralPath $chartsPath -PathType Container)){throw 'Use a local folder of synthetic PDF fixtures.'}
    $samples=@(Get-ChildItem -LiteralPath $chartsPath -Filter '*.pdf' -File | Where-Object {!($_.Attributes -band [IO.FileAttributes]::ReparsePoint)})
    if(!$samples.Count){throw 'No PDF fixtures found.'}
    $dest=Join-Path $work 'TestAssets\Charts'
    [IO.Directory]::CreateDirectory($dest)|Out-Null
    foreach($pdf in $samples){[IO.File]::Copy($pdf.FullName,(Join-Path $dest $pdf.Name))}
}
if('full' -in $steps){
    $required=$assetsNeeded+@('silent.wav','color-bars.avi')+@($chartsNeeded|ForEach-Object {"Charts\$_.pdf"})
    $manifest=foreach($name in $required){
        $file=Join-Path $work "TestAssets\$name"
        if(!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -le 0){
            throw "Full verification needs synthetic fixture $name. Pass -Assets with the complete local fixture directory."
        }
        [pscustomobject]@{Fixture=$name;Bytes=(Get-Item -LiteralPath $file).Length;SHA256=(Get-FileHash -LiteralPath $file).Hash}
    }
    $manifest|Export-Csv -LiteralPath (Join-Path $Results 'fixtures.tsv') -Delimiter ([char]9) -Encoding utf8NoBOM
}
$profile=[Guid]::NewGuid().ToString('N')
$failed=0
$report=Join-Path $Results 'results.tsv'
'Mode','Exit','Seconds','Outcome' -join [char]9 | Set-Content -LiteralPath $report
$originalPath=$env:PATH
try{
# The launch tests inherit a process-local search path, restored even on failure.
# Without an explicit fixture the verification cannot discover an unrelated encoder.
$env:PATH="$env:SystemRoot\System32;$env:SystemRoot;$env:SystemRoot\System32\WindowsPowerShell\v1.0"
if($EncoderBin){$env:PATH=$external+';'+$env:PATH}
foreach($mode in $steps) {
    $target=Join-Path $Results $mode
    $clock=[Diagnostics.Stopwatch]::StartNew()
    if($mode -in 'native','themes','native-encoder','native-controller','native-menu','native-headings'){
        # The no-argument pass gets a second, pristine profile. No saved settings from the package.
        [IO.Directory]::CreateDirectory($target)|Out-Null
        $native=Join-Path $work $(if($mode -eq 'themes'){'Appearance'}elseif($mode -in 'native-encoder','native-controller','native-menu','native-headings'){$mode}else{'No arguments'})
        [IO.Directory]::CreateDirectory((Join-Path $native 'Release'))|Out-Null
        foreach($file in $files){[IO.File]::Copy((Join-Path $work $file),(Join-Path $native $file))}
        $script=Join-Path $PSScriptRoot 'Design\Native.ps1'
        $options='-NonInteractive -NoProfile -NoLogo -STA -File "'+$script+'" -App "'+$native+'" -Results "'+$target+'"'
        $fixture=Join-Path $Results 'design-desk\Sunday gathering.presenter.json'
        if(Test-Path -LiteralPath $fixture){$options+=' -Fixture "'+$fixture+'"'}
        if($mode -eq 'themes'){$options+=' -Themes'}
        if($mode -in 'native-encoder','native-controller','native-menu','native-headings'){
            $options+=' -OperatorCheck '+$mode
            if($Classic){$options+=' -Classic'}
            if($EncoderBin -and $mode -eq 'native-encoder'){
                if($external -match '[%!"&|<>^\r\n]'){throw 'Use a local test path without shell metacharacters.'}
                $options+=' -EncoderPath "'+(Join-Path $external 'ffmpeg.exe')+'"'
            }
        }
        $code=[Isolated]::Run((Join-Path $PSHOME 'pwsh.exe'),$options,$TimeoutSeconds*1000)
        $file=Join-Path $target 'native.txt'
    } else {
        $id=[Guid]::NewGuid().ToString('N')
        $flags="--verify --evidence-id=$id"
        if($mode -ne 'full'){$flags+=" --$mode"}
        if($mode -like 'launch-*'){$flags+=" --launch-id=$profile"}
        if($LayoutAudit){$flags+=' --layout-audit'}
        if($Classic){$flags+=' --classic'}
        $code=[Isolated]::Run((Join-Path $work 'Launch PaxCue.cmd'),$flags,$TimeoutSeconds*1000)
        $folder=Join-Path $work "Release\rehearsal-$id"
        if(Test-Path -LiteralPath $folder){[IO.Directory]::Move($folder,$target)}
        $name=switch($mode){'full' {'verification.txt'} 'bench' {'benchmark.txt'} default {'quick.txt'}}
        $file=Join-Path $target $name
    }
    $result=if(Test-Path -LiteralPath $file){Get-Content -LiteralPath $file -Raw}else{''}
    $outcome='PASS'
    if($code -ne 0 -or !$result -or ($mode -in 'native','themes','native-encoder','native-controller','native-menu','native-headings' -and $result -notmatch 'ALL PASS')){$failed++;$outcome='FAIL'}
    if($mode -eq 'menu-commands' -and $outcome -eq 'PASS' -and $result -notmatch '^PASS slide menu'){
        $failed++;$outcome='INCOMPLETE'
    }
    if($mode -eq 'menu-keys' -and $outcome -eq 'PASS' -and $result -notmatch '^PASS Menu, Down, Right, Left and Escape'){
        $failed++;$outcome='INCOMPLETE'
    }
    if($mode -eq 'stream-setup' -and (($EncoderBin -and $result -notmatch 'Separate encoder verified') -or
        (!$EncoderBin -and $result -notmatch 'No optional encoder installed'))){
        if($outcome -eq 'PASS'){$failed++}
        $outcome='INCOMPLETE'
    }
    if($mode -in 'sustained','sustained-live','live-video','destinations','media-check','recording' -and $result -match 'UNVERIFIED|not exercised|skipped|part was left out|optional decoder unavailable'){
        if($outcome -eq 'PASS'){$failed++}
        $outcome='INCOMPLETE'
    }
    if($mode -eq 'design-desk' -and $CheckGroupColors -and $outcome -eq 'PASS'){
        $table=Join-Path $target 'group-colors.tsv'
        $samples=@(if(Test-Path -LiteralPath $table){Import-Csv -LiteralPath $table -Delimiter ([char]9)})
        # Exclude isolated pixels in artwork or antialiasing. The smallest swatch is 10 x 10.
        $visible=@($samples | Where-Object {[int]$_.MatchingPixels -ge 48})
        if($samples.Count -ne 21 -or $visible.Count -ne 21){
            $failed++;$outcome='FAIL'
            "Expected all 21 group color samples on screen. Found $($visible.Count). See $table"
        }else{"All 21 color samples match the original groups, including Live and Next."}
    }
    $elapsed=[Math]::Round($clock.Elapsed.TotalSeconds,2)
    $mode,$code,$elapsed,$outcome -join [char]9 | Add-Content -LiteralPath $report
    "[$outcome] $mode ($elapsed s, exit $code)"
    if($code -eq -1){"Timeout after $TimeoutSeconds s"}
    if($result){$result.Substring(0,[Math]::Min($result.Length,1500))}else{"Missing result file $file"}
}
}finally{$env:PATH=$originalPath}
if($failed){throw "$failed rehearsal mode(s) failed. See $report"}
