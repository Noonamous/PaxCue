param([string]$Destination = (Join-Path $PSScriptRoot 'PresenterStudio\MediaEncoder.exe'))
$ErrorActionPreference = 'Stop'
$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio C++ Build Tools required' }
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vc = Get-ChildItem -LiteralPath (Join-Path $vs 'VC\Tools\MSVC') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$sdkBase = 'C:\Program Files (x86)\Windows Kits\10'
$sdk = Get-ChildItem -LiteralPath (Join-Path $sdkBase 'Include') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$env:INCLUDE = "$($vc.FullName)\include;$($sdk.FullName)\ucrt;$($sdk.FullName)\shared;$($sdk.FullName)\um;$($sdk.FullName)\winrt"
$lib = Join-Path $sdkBase ('Lib\'+$sdk.Name)
$env:LIB = "$($vc.FullName)\lib\x64;$lib\ucrt\x64;$lib\um\x64"
$compiler = Join-Path $vc.FullName 'bin\Hostx64\x64\cl.exe'
$source = Join-Path $PSScriptRoot 'Studio.Core\MediaEncoder.cpp'
$obj = Join-Path $PSScriptRoot 'PresenterStudio\MediaEncoder.obj'
& $compiler /nologo /O2 /MT /EHsc /std:c++17 $source "/Fo$obj" "/Fe$Destination" /link mfplat.lib mfreadwrite.lib mfuuid.lib ole32.lib
if ($LASTEXITCODE -ne 0) { throw "Media encoder compile failed with $LASTEXITCODE" }
