#Requires -Version 7.2
# Use the candidate's actual WebControl and TeamServer on ephemeral loopback ports.
# -Fixture is a completed design-desk evidence directory, never a personal workspace.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$App,
    [Parameter(Mandatory)][string]$Fixture,
    [Parameter(Mandatory)][string]$Results,
    [ValidateSet('Classic','Pax')][string]$Theme='Classic',
    [ValidateRange(30,900)][int]$TimeoutSeconds=180,
    [ValidateSet('Auto','Chrome','Edge')][string]$Engine='Auto',
    [ValidateSet('Normal','Settled')][string]$RefreshCheck='Normal',
    [ValidateSet('Pointer','Enter','Space')][string]$MoreActivation='Pointer',
    [switch]$Worker
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows -or ![Environment]::Is64BitProcess -or [Environment]::Version.Major -lt 10){throw 'Use x64 PowerShell on .NET 10 or later.'}
foreach($path in @($App,$Fixture,$Results)){
    if($path -match '^\\|[%!"&|<>^]'){throw 'Use local test paths without shell metacharacters.'}
}
if(!$Worker){
    $App=(Resolve-Path -LiteralPath $App).Path
    $Fixture=(Resolve-Path -LiteralPath $Fixture).Path
    $Results=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Results)
    if(Test-Path -LiteralPath $Results){throw 'Use a fresh browser report directory.'}
    if(!(Test-Path -LiteralPath (Join-Path $App 'Release\Studio.Core.dll'))){throw 'Missing release assembly.'}
    foreach($file in 'Sunday gathering.presenter.json','audience.png','service-checks.txt','quick.txt'){
        if(!(Test-Path -LiteralPath (Join-Path $Fixture $file) -PathType Leaf)){throw "Incomplete design-desk evidence. Missing $file"}
    }
    if((Get-Content -LiteralPath (Join-Path $Fixture 'quick.txt') -Raw) -notmatch 'checks passed'){throw 'Expected a successful design-desk run.'}
    [IO.Directory]::CreateDirectory($Results)|Out-Null
    if(!('Isolated' -as [type])){Add-Type -Path (Join-Path $PSScriptRoot '..\Isolated.cs')}
    $argsLine='-NoProfile -NonInteractive -NoLogo -STA -File "'+$PSCommandPath+'" -App "'+$App+'" -Fixture "'+$Fixture+'" -Results "'+$Results+'" -Worker -Theme '+$Theme+' -Engine '+$Engine+' -RefreshCheck '+$RefreshCheck+' -MoreActivation '+$MoreActivation
    $rc=[Isolated]::Run((Join-Path $PSHOME 'pwsh.exe'),$argsLine,$TimeoutSeconds*1000)
    $file=Join-Path $Results 'browser.txt'
    if(Test-Path -LiteralPath $file){Get-Content -LiteralPath $file}
    if($rc -ne 0){throw "Browser rehearsal exited $rc. See $file"}
    return
}
$report=Join-Path $Results 'browser.txt'
$server=$null
$nodeProcess=$null
try {
    Add-Type -Path (Join-Path $PSScriptRoot 'Desktop.cs')
    [void][RehearsalWindows]::CheckedDesktop()
    $disposable=Join-Path $Results 'Disposable'
    [IO.Directory]::CreateDirectory($disposable)|Out-Null
    $installed=[ordered]@{
        Chrome=Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'
        Edge=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft\Edge\Application\msedge.exe'
    }
    $browser=$installed.GetEnumerator() | Where-Object {
        ($Engine -eq 'Auto' -or $_.Key -eq $Engine) -and (Test-Path -LiteralPath $_.Value -PathType Leaf)
    } | Select-Object -First 1 -ExpandProperty Value
    if(!$browser){throw "No installed browser matched the requested engine ($Engine)."}
    $node=(Get-Command node.exe -CommandType Application -ErrorAction Stop|Select-Object -First 1).Source
    $dll=Join-Path $disposable 'Studio.Core.dll'
    [IO.File]::Copy((Join-Path $App 'Release\Studio.Core.dll'),$dll)
    "Studio.Core.dll $((Get-FileHash -LiteralPath $dll).Hash)"|Set-Content -LiteralPath $report
    Add-Content -LiteralPath $report -Value "Theme $Theme"
    Add-Content -LiteralPath $report -Value "Requested engine $Engine. Refresh check $RefreshCheck. Show more input $MoreActivation."
    [void][Reflection.Assembly]::LoadFrom($dll)
    $refs=@((Get-ChildItem -LiteralPath "$PSHOME\ref" -File -Filter '*.dll').FullName)+@($dll)
    # PowerShell 7.7 may use a higher System.Runtime than the net10 assembly.
    Add-Type -Path (Join-Path $PSScriptRoot 'BrowserHost.cs') -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701'
    Add-Type -AssemblyName System.Drawing
    $image=[Drawing.Bitmap]::new((Join-Path $Fixture 'audience.png'))
    $buffer=[IO.MemoryStream]::new()
    try {
        $image.Save($buffer,[Drawing.Imaging.ImageFormat]::Jpeg)
        $server=[RehearsalBrowserHost]::new((Join-Path $Fixture 'Sunday gathering.presenter.json'),$buffer.ToArray(),($Theme -eq 'Pax'))
    }finally{$image.Dispose();$buffer.Dispose()}
    $info=[Diagnostics.ProcessStartInfo]::new($node)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WorkingDirectory=$Results
    $info.RedirectStandardInput=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.ArgumentList.Add((Join-Path $PSScriptRoot 'Browser.mjs'))
    $info.ArgumentList.Add($browser)
    $info.ArgumentList.Add($disposable)
    $info.ArgumentList.Add($RefreshCheck.ToLowerInvariant())
    $info.ArgumentList.Add($MoreActivation.ToLowerInvariant())
    $info.Environment.Remove('NODE_OPTIONS')|Out-Null
    $info.Environment['TEMP']=$disposable
    $info.Environment['TMP']=$disposable
    $nodeProcess=[Diagnostics.Process]::Start($info)
    $errors=$nodeProcess.StandardError.ReadToEndAsync()
    # Short-lived test capabilities stay on stdin. No tokens in files or process arguments.
    $nodeProcess.StandardInput.WriteLine($server.Configuration())
    $nodeProcess.StandardInput.Close()
    while(($line=$nodeProcess.StandardOutput.ReadLine()) -ne $null){Add-Content -LiteralPath $report -Value $line}
    $nodeProcess.WaitForExit()
    if($nodeProcess.ExitCode -ne 0){
        $message=$errors.GetAwaiter().GetResult()
        if($message){Add-Content -LiteralPath $report -Value ($message -replace '[0-9A-Fa-f]{32,48}','[redacted]')}
        throw 'Chromium did not finish the local browser checks.'
    }
    if($server.Commands -ne 10 -or $server.Slide -ne 4 -or $server.Replies -ne 1 -or $server.AwayChanges -ne 2){throw 'Unexpected in-memory show or volunteer state.'}
    Add-Content -LiteralPath $report -Value 'PASS  Ten commands returned the in-memory engine to slide 4. One fictional assignment was accepted and days away were added and removed.'
    if($RefreshCheck -eq 'Settled'){
        Add-Content -LiteralPath $report -Value 'DIAGNOSTIC PASS. Requires an independent normal pass.'
    }else{
        Add-Content -LiteralPath $report -Value 'ALL PASS'
    }
} catch {
    Add-Content -LiteralPath $report -Value ($_.Exception.Message -replace '[0-9A-Fa-f]{32,48}','[redacted]')
    Add-Content -LiteralPath $report -Value $_.ScriptStackTrace
    exit 1
} finally {
    if($nodeProcess -and !$nodeProcess.HasExited){$nodeProcess.Kill($true)}
    if($server){$server.Dispose()}
}
