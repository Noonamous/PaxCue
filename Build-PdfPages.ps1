param([string]$Destination = (Join-Path $PSScriptRoot 'PresenterStudio\PdfPages.exe'))
$ErrorActionPreference='Stop'
$vswhere='C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe';if(!(Test-Path -LiteralPath $vswhere)){throw 'Visual Studio C++ Build Tools required'}
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vc=Get-ChildItem -LiteralPath (Join-Path $vs 'VC\Tools\MSVC') -Directory|Sort-Object Name -Descending|Select-Object -First 1
$sdkBase='C:\Program Files (x86)\Windows Kits\10';$sdk=Get-ChildItem -LiteralPath (Join-Path $sdkBase 'Include') -Directory|Sort-Object Name -Descending|Select-Object -First 1
$env:INCLUDE="$($vc.FullName)\include;$($sdk.FullName)\ucrt;$($sdk.FullName)\shared;$($sdk.FullName)\um;$($sdk.FullName)\winrt;$($sdk.FullName)\cppwinrt"
$lib=Join-Path $sdkBase ('Lib\'+$sdk.Name);$env:LIB="$($vc.FullName)\lib\x64;$lib\ucrt\x64;$lib\um\x64"
$compiler=Join-Path $vc.FullName 'bin\Hostx64\x64\cl.exe'
$objects=Join-Path $PSScriptRoot 'PresenterStudio\obj'
[IO.Directory]::CreateDirectory($objects) | Out-Null
# Relative input prevents C++/WinRT error locations from embedding a private build directory.
$Destination=[IO.Path]::GetFullPath($Destination)
Push-Location -LiteralPath $PSScriptRoot
try {
& $compiler /nologo /O2 /MD /EHsc /std:c++20 /permissive- /utf-8 /bigobj 'Studio.Core\PdfPages.cpp' "/Fo$objects\PdfPages.obj" "/Fe$Destination" /link windowsapp.lib /DYNAMICBASE /NXCOMPAT
if($LASTEXITCODE-ne 0){throw "PDF page helper build failed: $LASTEXITCODE"}
}finally{Pop-Location}
