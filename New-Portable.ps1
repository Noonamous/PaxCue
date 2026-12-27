#Requires -Version 7.2
param([Parameter(Mandatory)][string]$DotnetRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=$PSScriptRoot
$out=Join-Path $root 'out'
$build=Join-Path $out 'publish'
$exe=Join-Path $DotnetRoot 'dotnet.exe'
$helpers='LiveCamera','MediaEncoder','ProcessAudio','RenderAudio','PdfPages'
$package=Join-Path $out 'PaxCue v0.2.1 Preview'
$target=Join-Path $package 'Release'
if(Test-Path -LiteralPath $package){throw 'Refusing to reuse a package folder.'}
New-Item -ItemType Directory -Path $package,$target|Out-Null
$files=@('PresenterStudio.dll','Studio.Core.dll','PresenterStudio.deps.json','PresenterStudio.runtimeconfig.json')+@($helpers|ForEach-Object {"$_.exe"})
foreach($name in $files){[IO.File]::Copy((Join-Path $build $name),(Join-Path $target $name))}
foreach($name in 'Launch PaxCue.cmd','QUICK START.txt','RELEASE NOTES.txt','NOTICES.txt','LICENSE'){
 [IO.File]::Copy((Join-Path $root $name),(Join-Path $package $name))
}
if((Get-Item "$target\PresenterStudio.dll").VersionInfo.ProductVersion -ne '0.2.1-preview'){throw 'Preview version does not match.'}
# Scan the released program for builder-specific paths before creating the archive.
foreach($item in Get-ChildItem -LiteralPath $target -File){
 $raw=[IO.File]::ReadAllBytes($item.FullName)
 $view=[Text.Encoding]::Latin1.GetString($raw).Replace([string][char]0,'')
 if($view.Contains($root,[StringComparison]::OrdinalIgnoreCase) -or $view -match '[a-z]:\\Users\\'){
  throw "Build path detected in $($item.Name). No archive created."
 }
}
$manifest=foreach($item in Get-ChildItem -LiteralPath $package -Recurse -File |Sort-Object FullName){
 (Get-FileHash -LiteralPath $item.FullName).Hash+'  '+[IO.Path]::GetRelativePath($package,$item.FullName).Replace('\','/')
}
$manifest | Set-Content -LiteralPath "$package\SHA256SUMS.txt" -Encoding utf8NoBOM
$zip=Join-Path $out 'PaxCue-v0.2.1-Preview-win-x64.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($package,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
Get-FileHash -LiteralPath $zip |Format-List Hash,Path
