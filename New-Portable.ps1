#Requires -Version 7.2
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=$PSScriptRoot
$out=Join-Path $root 'out'
$build=Join-Path $out 'publish'
$version='0.2.2-review.5'
$package=Join-Path $out "PaxCue $version"
$target=Join-Path $package 'Release'
if(Test-Path -LiteralPath $package){throw 'Refusing to reuse a package folder.'}
New-Item -ItemType Directory -Path $package,$target|Out-Null
$files=@('PaxCue.dll','PaxCue.Classic.dll','Studio.Core.dll','PaxCue.deps.json','PaxCue.runtimeconfig.json','PaxCue.Worker.dll','PaxCue.Worker.deps.json','PaxCue.Worker.runtimeconfig.json')
foreach($name in $files){[IO.File]::Copy((Join-Path $build $name),(Join-Path $target $name))}
$guides=@('Launch PaxCue.cmd','QUICK START.txt','RELEASE NOTES.txt','NOTICES.txt','LICENSE')
foreach($name in $guides){
 [IO.File]::Copy((Join-Path $root $name),(Join-Path $package $name))
}
if((Get-Item "$target\PaxCue.dll").VersionInfo.ProductVersion -ne $version){throw 'Preview version does not match.'}
# Only the named first-party files above enter the portable build. The operator
# can choose a separate local encoder later. Never inherit tools from PATH.
# Scan the released program for builder-specific paths before creating the archive.
foreach($item in Get-ChildItem -LiteralPath $target -File){
 $raw=[IO.File]::ReadAllBytes($item.FullName)
 $view=[Text.Encoding]::Latin1.GetString($raw).Replace([string][char]0,'')
 if($view.Contains($root,[StringComparison]::OrdinalIgnoreCase) -or $view -match '[a-z]:\\Users\\'){
  throw "Build path detected in $($item.Name). No archive created."
 }
}
$payload=($guides+@($files|ForEach-Object {"Release/$_"}))|Sort-Object
$manifest=foreach($relative in $payload){
 (Get-FileHash -LiteralPath (Join-Path $package $relative)).Hash+'  '+$relative
}
$manifest | Set-Content -LiteralPath "$package\SHA256SUMS.txt" -Encoding utf8NoBOM
$check=Join-Path $root 'tests\Check-Portable.ps1'
& $check -PackageRoot $package -Version $version -PublishRoot $build
$zip=Join-Path $out "PaxCue-$version-win-x64.zip"
$archive=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
try {
 foreach($relative in $payload+@('SHA256SUMS.txt')){
  [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $package $relative),
      "PaxCue $version/$relative",[IO.Compression.CompressionLevel]::Optimal)
 }
}finally{$archive.Dispose()}
& $check -Zip $zip -Version $version -PublishRoot $build
$receipt=Get-FileHash -LiteralPath $zip -Algorithm SHA256
($receipt.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($zip)) | Set-Content -LiteralPath "$zip.sha256" -Encoding utf8NoBOM
$receipt|Format-List Hash,Path
