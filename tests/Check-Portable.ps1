#Requires -Version 7.2
# Inspect the ZIP or a pristine extraction without loading app code. Membership
# comes from this fixed list, never from the archive's own unsigned manifest.
[CmdletBinding(DefaultParameterSetName='Archive')]
param(
    [Parameter(Mandatory,ParameterSetName='Archive')][string]$Zip,
    [Parameter(Mandatory,ParameterSetName='Extracted')][string]$PackageRoot,
    [string]$Version='0.2.2-review.5',
    [string]$PublishRoot
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$source=Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'RuntimePolicy.ps1')
$top=@('LICENSE','Launch PaxCue.cmd','NOTICES.txt','QUICK START.txt','RELEASE NOTES.txt')
$apps=@('PaxCue','PaxCue.Worker')
$assemblies=@('PaxCue','PaxCue.Classic','PaxCue.Worker','Studio.Core')
$payload=$top+@($assemblies|ForEach-Object {"Release/$_.dll"})+@($apps|ForEach-Object {"Release/$_.deps.json";"Release/$_.runtimeconfig.json"})
$expected=$payload+@('SHA256SUMS.txt')
$hashes=@{}
$text=@{}
$encoding=[Text.UTF8Encoding]::new($false,$true)
function Assert-Assembly([string]$Name,[byte[]]$Data){
    $bytes=[IO.MemoryStream]::new($Data,$false)
    try {
        $reader=[Reflection.PortableExecutable.PEReader]::new($bytes)
        try {
            if(!$reader.HasMetadata){throw "No managed metadata in $Name"}
            $metadata=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
            $assembly=$metadata.GetAssemblyDefinition()
            $identity=$metadata.GetString($assembly.Name)
            if("Release/$identity.dll" -cne $Name){throw "Assembly mismatch for $Name"}
            if($identity -notin 'PaxCue','PaxCue.Classic','PaxCue.Worker'){return}
            $product=$null
            foreach($handle in $assembly.GetCustomAttributes()){
                $attribute=$metadata.GetCustomAttribute($handle)
                if($attribute.Constructor.Kind -ne 'MemberReference'){continue}
                $constructor=$metadata.GetMemberReference([Reflection.Metadata.MemberReferenceHandle]$attribute.Constructor)
                if($constructor.Parent.Kind -ne 'TypeReference'){continue}
                $type=$metadata.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$constructor.Parent)
                if($metadata.GetString($type.Name) -ne 'AssemblyInformationalVersionAttribute'){continue}
                $value=$metadata.GetBlobReader($attribute.Value)
                if($value.ReadUInt16() -eq 1){$product=$value.ReadSerializedString()}
            }
            if($product -cne $Version){throw "Product version mismatch for $Name"}
        } finally {$reader.Dispose()}
    } finally {$bytes.Dispose()}
}
function Read-Member([string]$Name,[IO.Stream]$Stream,[long]$Length){
    if($Name -cnotin $expected -or $hashes.ContainsKey($Name)){throw "Unexpected or duplicate package member $Name"}
    $binary=$Name.EndsWith('.dll',[StringComparison]::Ordinal)
    $limit=if($binary){32MB}else{256KB}
    if($Length -le 0 -or $Length -gt $limit){throw "Unexpected member size for $Name"}
    $data=[byte[]]::new($Length)
    $used=0
    while($used -lt $Length){
        $count=$Stream.Read($data,$used,$Length-$used)
        if(!$count){throw "Truncated $Name"}
        $used+=$count
    }
    if($Stream.ReadByte() -ne -1){throw "Excess data for $Name"}
    $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($data))
    $hashes[$Name]=$digest
    if($binary){Assert-Assembly $Name $data}else{$text[$Name]=$encoding.GetString($data)}
    if($Name -cin $top){
        if((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $source $Name)).Hash -cne $digest){throw "Source mismatch for $Name"}
    }elseif($PublishRoot -and $Name.StartsWith('Release/')){
        if((Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $PublishRoot $Name.Substring(8))).Hash -cne $digest){throw "Publish mismatch for $Name"}
    }
}
if($PSCmdlet.ParameterSetName -eq 'Archive'){
    $archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Zip).Path)
    try{
        $prefix="PaxCue $Version/"
        foreach($part in $archive.Entries){
            if(!$part.FullName.StartsWith($prefix,[StringComparison]::Ordinal) -or
                ($part.ExternalAttributes -band 0x400) -or (($part.ExternalAttributes -shr 16) -band 0xf000) -eq 0xa000){
                throw 'Unexpected ZIP root or linked member'
            }
            $stream=$part.Open()
            try {Read-Member $part.FullName.Substring($prefix.Length) $stream $part.Length}finally{$stream.Dispose()}
        }
    } finally {$archive.Dispose()}
}else{
    $folder=(Resolve-Path -LiteralPath $PackageRoot).Path
    foreach($sub in '','Release'){
        $dir=Get-Item -LiteralPath (Join-Path $folder $sub) -Force
        if(!$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Invalid package directory'}
        foreach($file in Get-ChildItem -LiteralPath $dir.FullName -Force){
            $name=[IO.Path]::GetRelativePath($folder,$file.FullName).Replace('\','/')
            if($file.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link in package'}
            if($file.PSIsContainer){
                if($name -cne 'Release'){throw "Unexpected directory $name"}
                continue
            }
            $stream=$file.OpenRead()
            try {Read-Member $name $stream $file.Length}finally{$stream.Dispose()}
        }
    }
}
foreach($name in $expected){if(!$hashes.ContainsKey($name)){throw "Missing $name"}}
$listed=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach($line in ($text['SHA256SUMS.txt'].TrimEnd([char[]]@(13,10)) -split '\r?\n')){
    if($line -cnotmatch '^([0-9A-Fa-f]{64})  (.+)$'){throw 'Invalid manifest line'}
    $name=$Matches[2]
    if($name -cnotin $payload -or !$listed.Add($name) -or $hashes[$name] -ne $Matches[1]){throw "Invalid manifest entry for $name"}
}
if($listed.Count -ne $payload.Count){throw 'Incomplete manifest'}
foreach($app in $apps){
    $deps=$text["Release/$app.deps.json"]|ConvertFrom-Json -AsHashtable
    $local=if($app -eq 'PaxCue'){@('PaxCue','PaxCue.Classic','Studio.Core')}else{@('PaxCue.Worker')}
    $found=@($deps.libraries.Keys|ForEach-Object {
        if($deps.libraries[$_].type -cne 'project'){throw "Unexpected external dependency in $app"}
        $_.Split('/')[0]
    })
    if(Compare-Object -CaseSensitive $local $found){throw "Unexpected project references in $app"}
    Assert-PaxCueRuntimeConfig -Name $app -Text $text["Release/$app.runtimeconfig.json"]
}
if(!$text['LICENSE'].Contains('MIT License') -or !$text['NOTICES.txt'].Contains('This package contains no FFmpeg or FFprobe binaries')){
    throw 'Missing license or external encoder terms'
}
"PASS $Version $($PSCmdlet.ParameterSetName) | $($hashes.Count) exact files | $($listed.Count) SHA-256 entries | 4 managed first-party assemblies | source-matched notices, license, launcher and guides | no external packages or encoder binaries"
