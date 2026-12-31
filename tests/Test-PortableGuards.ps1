#Requires -Version 7.2
# Local negative tests. Only alter throwaway copies of the pristine ZIP.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Zip,
    [Parameter(Mandatory)][string]$Results,
    [string]$Version='0.2.2-review.5'
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$check=Join-Path $PSScriptRoot 'Check-Portable.ps1'
$original=(Resolve-Path -LiteralPath $Zip).Path
$start=(Get-FileHash -LiteralPath $original).Hash
& $check -Zip $original -Version $Version
# Exercise the policy on the actual publish configuration, independently of
# the manifest. These negative cases live in memory and never run dotnet.
. (Join-Path $PSScriptRoot 'RuntimePolicy.ps1')
$contents=[IO.Compression.ZipFile]::OpenRead($original)
try {
    foreach($app in 'PaxCue','PaxCue.Worker'){
        $member=$contents.GetEntry("PaxCue $Version/Release/$app.runtimeconfig.json")
        $reader=[IO.StreamReader]::new($member.Open())
        try{$config=$reader.ReadToEnd()}finally{$reader.Dispose()}
        Assert-PaxCueRuntimeConfig -Name $app -Text $config
        foreach($failure in 'old Core','old Desktop','preview','major','missing Desktop','override','missing policy'){
            $root=$config|ConvertFrom-Json -AsHashtable
            $options=$root.runtimeOptions
            $baseFramework=$options.frameworks|Where-Object name -eq 'Microsoft.NETCore.App'
            $desktop=$options.frameworks|Where-Object name -eq 'Microsoft.WindowsDesktop.App'
            switch($failure){
                'old Core' {$baseFramework.version='10.0.14'}
                'old Desktop' {$desktop.version='10.0.15'}
                'preview' {$desktop.version='10.0.17-preview.1'}
                'major' {$options.rollForward='LatestMajor'}
                'missing Desktop' {$options.frameworks=@($baseFramework)}
                'override' {$desktop['rollForward']='Major'}
                'missing policy' {$options.Remove('rollForward')}
            }
            $rejected=$false
            try{Assert-PaxCueRuntimeConfig -Name $app -Text ($root|ConvertTo-Json -Depth 8 -Compress)}
            catch{if(!$_.Exception.Message.StartsWith('Runtime policy rejected ')){throw};$rejected=$true}
            if(!$rejected){throw "Accepted invalid $app runtime policy ($failure)"}
            "PASS refused $app runtime policy ($failure)"
        }
    }
} finally {$contents.Dispose()}
if(Test-Path -LiteralPath $Results){throw 'Use a new test folder.'}
$folder=(New-Item -Path $Results -ItemType Directory).FullName
$prefix="PaxCue $Version/"
$tests=@(
    @('extra-encoder','Tools/ffmpeg.exe','add','Unexpected or duplicate'),
    @('extra-probe','ffprobe.exe','add','Unexpected or duplicate'),
    @('profile','Preferences/session.json','add','Unexpected or duplicate'),
    @('path','../unused.txt','add','Unexpected or duplicate'),
    @('duplicate','Launch PaxCue.cmd','add','Unexpected or duplicate'),
    @('case','release/PaxCue.dll','add','Unexpected or duplicate'),
    @('missing','LICENSE','omit','Missing LICENSE'),
    @('notice','NOTICES.txt','alter','Source mismatch'),
    @('changed','Release/PaxCue.runtimeconfig.json','alter','Invalid manifest entry'),
    @('manifest','SHA256SUMS.txt','repeat','Invalid manifest entry')
)
foreach($case in $tests){
    $label,$name,$op,$expected=$case
    $bad=Join-Path $folder "$label.zip"
    [IO.File]::Copy($original,$bad)
    $zipCopy=[IO.Compression.ZipFile]::Open($bad,[IO.Compression.ZipArchiveMode]::Update)
    try{
        $path=$prefix+$name
        if($op -eq 'add'){
            $part=$zipCopy.CreateEntry($path)
            $data=[Text.Encoding]::UTF8.GetBytes('Inert test fixture')
        }else{
            $part=$zipCopy.GetEntry($path)
            if($op -eq 'omit'){$part.Delete()}
            if($op -eq 'alter'){$data=[byte[]]@(32)}
            if($op -eq 'repeat'){
                $reader=[IO.StreamReader]::new($part.Open())
                try{$line=$reader.ReadLine()}finally{$reader.Dispose()}
                $data=[Text.Encoding]::UTF8.GetBytes($line+[Environment]::NewLine)
            }
        }
        if($op -ne 'omit'){
            $output=$part.Open()
            try{$output.Position=$output.Length;$output.Write($data,0,$data.Length)}finally{$output.Dispose()}
        }
    }finally{$zipCopy.Dispose()}
    $rejection=$null
    try{& $check -Zip $bad -Version $Version|Out-Null}catch{$rejection=$_.Exception.Message}
    if(!$rejection -or !$rejection.StartsWith($expected)){throw "Missing or unexpected rejection of $label ($rejection)"}
    "PASS refused $label | $rejection"
}
$rejection=$null
try{& $check -Zip $original -Version 'unexpected-build'|Out-Null}catch{$rejection=$_.Exception.Message}
if($rejection -ne 'Unexpected ZIP root or linked member'){throw 'Unexpected version accepted'}
if((Get-FileHash -LiteralPath $original).Hash -ne $start){throw 'Original changed'}
'PASS refused wrong version | original ZIP unchanged'
