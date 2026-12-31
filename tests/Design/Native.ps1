#Requires -Version 7.2
# Called only by Design-Rehearsal.ps1 or SetupActivation.ps1 inside tests/Isolated.cs.
using namespace System.Windows.Automation
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Results,[string]$Fixture,[switch]$Themes,
    [string]$SetupActivation,[ValidateSet('native-encoder','native-controller','native-menu','native-headings')][string]$OperatorCheck,[string]$EncoderPath,[switch]$Classic)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$log=Join-Path $Results 'native.txt'
$report=Join-Path $Results 'native-controls.tsv'
'View','Class','Name','Status','Enabled','OnScreen','Left','Top','Width','Height' -join [char]9 | Set-Content -LiteralPath $report
$process=$null
function Write-Result([string]$message){Add-Content -LiteralPath $log -Value $message}
function Assert-Step([bool]$condition,[string]$message){
    if(!$condition){throw $message}
    Write-Result "PASS  $message"
}
function Wait-For([scriptblock]$test,[string]$label,[int]$ms=15000){
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do {
        try {
            $answer=& $test
            if($answer){return $answer}
        } catch [ElementNotAvailableException] {
            # A WPF element may have been replaced between lookups.
        } catch [System.Runtime.InteropServices.COMException] {}
        Start-Sleep -Milliseconds 100
    } while($clock.ElapsedMilliseconds -lt $ms)
    if($process -and !$process.HasExited) {
        try {
            foreach($handle in [RehearsalWindows]::Windows($process.Id)){
                $target=[AutomationElement]::FromHandle($handle)
                if($target.Current.ProcessId -ne $process.Id){continue}
                if($target.Current.ControlType -ne [ControlType]::Window){continue}
                Write-Control 'Timeout window' $target
                foreach($b in $target.FindAll([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Button))){
                    Write-Control 'Timeout control' $b
                }
            }
        }catch{Write-Result ("NOTE  Could not read the timed-out test window. "+$_.Exception.Message)}
    }
    throw "Timed out waiting for $label"
}
function Find-Window([string]$name) {
    foreach($handle in [RehearsalWindows]::Windows()){
        $candidate=[AutomationElement]::FromHandle($handle)
        # The caption can precede WPF's automation provider. A UIA root
        # obtained at that point can keep the native HWND provider with no
        # descendants even after WPF has rendered every button. Acquire the
        # WPF peer and a connected control before retaining this root.
        if($candidate.Current.Name -notlike $name){continue}
        if($candidate.Current.ControlType -ne [ControlType]::Window -or $candidate.Current.ClassName -ne 'Window'){continue}
        $ready=$candidate.FindFirst([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Button))
        if($ready){return $candidate}
    }
}
function Get-Button($window,[string]$name) {
    $condition=[AndCondition]::new(
        [PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Button),
        [PropertyCondition]::new([AutomationElement]::NameProperty,$name))
    # If the toolbar and a secondary panel share an accessible name, prefer a visible full-size target.
    $chosen=$null
    $area=0
    foreach($element in $window.FindAll([TreeScope]::Descendants,$condition)){
        if($element.Current.IsOffscreen){continue}
        $box=$element.Current.BoundingRectangle
        if($box.Width*$box.Height -gt $area){$area=$box.Width*$box.Height;$chosen=$element}
    }
    return $chosen
}
function Invoke-Button($window,[string]$name) {
    $button=Wait-For {Get-Button $window $name} $name
    if(!$button.Current.IsEnabled){throw "Disabled command $name"}
    $button.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
}
function Get-OpeningSlides($window) {
    # Use the real UI Automation peers for the first five cues. Re-reading each peer's
    # current status is much faster than repeatedly searching an animated visual tree.
    $condition=[PropertyCondition]::new([AutomationElement]::ClassNameProperty,'SlideCue')
    $slides=@{}
    foreach($slide in $window.FindAll([TreeScope]::Descendants,$condition)){
        if($slide.Current.Name -match '^Slide ([1-5]):'){$slides[[int]$Matches[1]]=$slide}
        if($slides.Count -eq 5){return $slides}
    }
}
function Write-Control([string]$view,$element){
    $properties=$element.Current
    if($properties.ProcessId -ne $process.Id){throw 'The accessible control belongs to another window.'}
    $box=$properties.BoundingRectangle
    $row=@($view,$properties.ClassName,($properties.Name -replace '[\r\n\t]',' '),$properties.ItemStatus,
        $properties.IsEnabled,(!$properties.IsOffscreen),$box.Left,$box.Top,$box.Width,$box.Height)
    $row -join [char]9 | Add-Content -LiteralPath $report
}
function Save-ClientWindow($window,[string]$name) {
    # Print only this window. Some display adapters do not expose a composed image on private desktops.
    Start-Sleep -Milliseconds 500
    $box=$window.Current.BoundingRectangle
    $bitmap=[Drawing.Bitmap]::new([int]$box.Width,[int]$box.Height,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
    try {
        $g=[Drawing.Graphics]::FromImage($bitmap)
        $dc=$g.GetHdc()
        try {$ok=[RehearsalWindows]::Capture([IntPtr]$window.Current.NativeWindowHandle,$window.Current.ProcessId,$dc)}
        finally {$g.ReleaseHdc($dc);$g.Dispose()}
        $palette=[Collections.Generic.HashSet[int]]::new()
        for($y=10;$y -lt $bitmap.Height-10;$y+=10){
            for($x=10;$x -lt $bitmap.Width-10;$x+=10){[void]$palette.Add($bitmap.GetPixel($x,$y).ToArgb())}
        }
        if(!$ok -or $palette.Count -lt 12){Write-Result "NOTE  Native window image unavailable for $name (PrintWindow $ok, colors $($palette.Count))";return}
        $bitmap.Save((Join-Path $Results ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
        Write-Result "Saved $name at $($bitmap.Width) x $($bitmap.Height)"
    }finally{$bitmap.Dispose()}
}
function Start-Desk([string]$windowName){
    $info=[Diagnostics.ProcessStartInfo]::new((Join-Path ([Environment]::SystemDirectory) 'cmd.exe'),
        ('/d /s /c ""'+(Join-Path $App 'Launch PaxCue.cmd')+'""'))
    $info.WorkingDirectory=$App
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $launcher=[Diagnostics.Process]::Start($info)
    if(!$launcher.WaitForExit(30000) -or $launcher.ExitCode -ne 0){throw 'No-argument launcher failed.'}
    $window=Wait-For {Find-Window $windowName} $windowName 30000
    $running=[Diagnostics.Process]::GetProcessById($window.Current.ProcessId)
    [void]$running.Handle
    $module=Join-Path $App 'Release\PaxCue.dll'
    Assert-Step ($running.Modules.FileName -contains $module) "No-argument launcher opened the tested PaxCue.dll as PID $($running.Id)"
    $script:process=$running
    return $window
}
function Close-Desk($window){
    if(![RehearsalWindows]::Close([IntPtr]$window.Current.NativeWindowHandle,$process.Id)){throw 'Could not post WM_CLOSE'}
    [void](Wait-For {$process.HasExited} 'normal desk process exit' 24000)
    Assert-Step ($process.ExitCode -eq 0) "Native window closed normally (exit $($process.ExitCode))"
    $script:process=$null
}
try {
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Drawing
    Add-Type -Path (Join-Path $PSScriptRoot 'Desktop.cs')
    [void][RehearsalWindows]::CheckedDesktop()
    $pref=Join-Path $App 'Preferences'
    if(Test-Path -LiteralPath $pref){throw 'Expected a fresh disposable profile.'}
    if($OperatorCheck){
        if((Split-Path $App -Leaf) -ne $OperatorCheck){throw 'Expected a dedicated disposable operator profile.'}
        . (Join-Path $PSScriptRoot 'Themes.ps1')
        . (Join-Path $PSScriptRoot 'OperatorSteps.ps1')
        Test-OperatorWindow
        Write-Result 'ALL PASS'
        exit 0
    }
    if($SetupActivation){
        if((Split-Path $App -Leaf) -ne 'Setup activation'){throw 'Expected an isolated setup profile.'}
        . (Join-Path $PSScriptRoot 'Themes.ps1')
        . (Join-Path $PSScriptRoot 'SetupSteps.ps1')
        Test-SetupActivation $SetupActivation
        Write-Result 'ALL PASS'
        exit 0
    }
    if($Themes){
        if((Split-Path $App -Leaf) -ne 'Appearance' -or !$Fixture){throw 'Expected a generated fixture and disposable appearance profile.'}
        . (Join-Path $PSScriptRoot 'Themes.ps1')
        Test-ThemeSelection
        Write-Result 'ALL PASS'
        exit 0
    }
    if((Split-Path $App -Leaf) -ne 'No arguments'){throw 'Expected the no-argument test profile.'}
    $setup=Start-Desk 'PaxCue setup'
    $skip=Wait-For {Get-Button $setup 'Skip setup'} 'setup controls'
    Write-Control 'Setup' $skip
    Save-ClientWindow $setup 'setup'
    Invoke-Button $setup 'Skip setup'
    $window=Wait-For {if(!(Find-Window 'PaxCue setup')){Find-Window 'PaxCue*'}} 'the main window'
    Assert-Step ($window.Current.ProcessId -eq $process.Id) 'Skip setup returned to the same desk'
    $settings=Get-Button $window 'Settings'
    Assert-Step ($null -eq $settings -or $settings.Current.AcceleratorKey -ne 'Ctrl+,') 'A fresh install opens in Classic after setup is skipped'
    $advance=Wait-For {Get-Button $window 'Take the next slide'} 'the next slide command'
    Write-Control 'First run' $advance
    $transport=Wait-For {Get-Button $window 'Next'} 'Next transport on a fresh installation'
    Write-Control 'First run' $transport
    $drawers=$window.FindAll([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::NameProperty,'Media items'))
    $openMedia=@($drawers|Where-Object {!$_.Current.IsOffscreen})
    Assert-Step ($transport.Current.IsEnabled -and $openMedia.Count -eq 0) 'A fresh install shows the Next transport with the media bin closed'
    Save-ClientWindow $window 'first-run'
    if($Fixture){
        Close-Desk $window
        $show=Join-Path $App 'Sunday gathering.presenter.json'
        [IO.File]::Copy($Fixture,$show)
        $playlist=(Get-Content -LiteralPath $show -Raw | ConvertFrom-Json -Depth 64).Playlists[0].Id
        $settings=@{Version=1;Theme='Pax';RestoreLast=$true;SetupComplete=$true;NextBar=$true;HideMedia=$true;Recent=@(@{Path=$show;Playlist=$playlist})}
        $settings | ConvertTo-Json -Depth 5 -Compress | Set-Content -LiteralPath (Join-Path $pref 'session.json') -Encoding utf8NoBOM
        $window=Start-Desk 'PaxCue*Sunday gathering*'
        Write-Result 'PASS  A fresh launch reopened the generated Sunday gathering'
    }
    $advance=Wait-For {Get-Button $window 'Take the next slide'} 'next-slide preview ready'
    $transport=Wait-For {Get-Button $window 'Next'} 'Next transport ready'
    $black=Wait-For {Get-Button $window 'Black'} 'blackout control'
    $audience=Wait-For {Get-Button $window 'Audience'} 'audience status'
    $stage=Wait-For {Get-Button $window 'Stage'} 'stage status'
    $slides=Wait-For {Get-OpeningSlides $window} 'opening slides'
    [void](Wait-For {$slides[1].Current.ItemStatus -eq 'Next'} 'first cue in standby')
    Assert-Step ($audience.Current.ItemStatus -eq 'Off' -and $stage.Current.ItemStatus -eq 'Off') 'Audience and stage were off at startup'
    foreach($control in @($advance,$transport,$black,$audience,$stage,$slides[1])){Write-Control 'Standby' $control}
    for($i=1;$i -le 4;$i++){
        $button=if($i -eq 2){$advance}else{$transport}
        $button.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
        $slide=$slides[$i]
        $following=$slides[($i+1)]
        [void](Wait-For {$slide.Current.ItemStatus -eq 'Live' -and $following.Current.ItemStatus -eq 'Next'} "live and next after slide $i")
        Write-Control "Take $i" $slide
        Write-Control "Take $i" $following
        Write-Result "PASS  One invocation of $($button.Current.Name) advanced to $($slide.Current.Name)"
    }
    Save-ClientWindow $window 'operator'
    $cover=$black.GetCurrentPattern([InvokePattern]::Pattern)
    $cover.Invoke()
    [void](Wait-For {$slides[4].Current.ItemStatus -ne 'Live'} 'blackout removed the live marker')
    Write-Control 'Blackout' $black
    Write-Control 'Blackout' $slides[4]
    $cover.Invoke()
    [void](Wait-For {$slides[4].Current.ItemStatus -eq 'Live' -and $slides[5].Current.ItemStatus -eq 'Next'} 'return from blackout')
    Write-Control 'Restore' $black
    Write-Control 'Restore' $slides[4]
    Write-Result 'PASS  Black removed the live marker, then restored the same slide with the same next cue'
    foreach($control in @($audience,$stage)){Write-Control 'Service' $control}
    Assert-Step ($audience.Current.ItemStatus -eq 'Off' -and $stage.Current.ItemStatus -eq 'Off') 'Screen outputs stayed off during the service'
    if($Fixture) {
        $marker=Join-Path $pref 'open-service.json'
        [void](Wait-For {if(Test-Path -LiteralPath $marker){
            $service=Get-Content -LiteralPath $marker -Raw|ConvertFrom-Json
            $service.Live -and $service.Showing -and $service.Screens -eq 0 -and $service.WorkspaceName -eq 'Sunday gathering'
        }} 'durable rehearsal marker')
        Assert-Step ((Get-FileHash -LiteralPath $Fixture).Hash -eq (Get-FileHash -LiteralPath $show).Hash) 'Advancing four slides left the saved show byte-identical'
    }
    Close-Desk $window
    Assert-Step (!(Test-Path -LiteralPath (Join-Path $pref 'open-service.json'))) 'No interrupted-service marker after a clean close'
    Assert-Step (!(Test-Path -LiteralPath (Join-Path $App 'Logs\unexpected-errors.txt'))) 'No unexpected errors recorded'
    Write-Result 'ALL PASS'
    exit 0
} catch {
    Write-Result ('FAIL  '+$_.Exception.ToString())
    Write-Result $_.ScriptStackTrace
    # Only a process verified by its private desktop and exact candidate module may be ended.
    if($process -and !$process.HasExited){$process.Kill();[void]$process.WaitForExit(5000)}
    exit 1
}
