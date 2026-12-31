# Dot-sourced by Native.ps1 only after the unique private desktop has been verified.
using namespace System.Windows.Automation

function Get-OperatorPopup([string]$caption){
    foreach($handle in [RehearsalWindows]::Windows($process.Id)){
        $target=[AutomationElement]::FromHandle($handle)
        if($target.Current.ProcessId -eq $process.Id -and $target.Current.Name -eq $caption){return $target}
    }
}
function Get-OperatorItem([string]$label){
    $query=[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::MenuItem)
    $query=[AndCondition]::new($query,[PropertyCondition]::new([AutomationElement]::NameProperty,$label))
    foreach($handle in [RehearsalWindows]::Windows($process.Id)){
        $popup=[AutomationElement]::FromHandle($handle)
        if($popup.Current.ProcessId -ne $process.Id){continue}
        foreach($item in $popup.FindAll([TreeScope]::Descendants,$query)){
            if(!$item.Current.IsOffscreen -and (!$label -or $item.Current.Name -eq $label)){return $item}
        }
    }
}
function Test-DeskHeadings($window,[string]$theme){
    # Use the real title menu on the no-argument desk. Expand headers only.
    # No exposure to the public desktop, physical inputs or screen actions.
    $slides=Get-OpeningSlides $window
    $status=@(1..5|ForEach-Object {$slides[$_].Current.ItemStatus})
    $pairs=@(@('File','Workspace preferences…'),@('Screens','Stage designer…'))
    $failures=@()
    foreach($pair in $pairs){
        $title=$pair[0]
        $heading=Wait-For {Get-OperatorItem $title} "$theme $title heading" 4000
        Write-Control "$theme $title heading" $heading
        Assert-Step ($heading.Current.IsEnabled -and $heading.Current.IsKeyboardFocusable) "$theme $title available"
        $expand=$heading.GetCurrentPattern([ExpandCollapsePattern]::Pattern)
        try{
            $expand.Expand()
            Start-Sleep -Milliseconds 360
            Write-Result "$theme $title expanded state $($expand.Current.ExpandCollapseState)"
            $item=Wait-For {Get-OperatorItem $pair[1]} "$title open command" 3600
            Write-Control "$theme $title item" $item
            Assert-Step ($expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Expanded -and $item.Current.IsEnabled -and !$item.Current.IsOffscreen) "$theme $title stays open with commands available"
            foreach($handle in [RehearsalWindows]::Windows($process.Id)){
                if($handle -eq [IntPtr]$window.Current.NativeWindowHandle){continue}
                $other=[AutomationElement]::FromHandle($handle)
                $area=$other.Current.BoundingRectangle
                if($other.Current.ProcessId -eq $process.Id -and $area.Contains($item.Current.BoundingRectangle)){
                    Save-ClientWindow $other "menu-$title"
                    break
                }
            }
        }catch{
            $failures+="$title $($_.Exception.Message)"
            Write-Result "FAIL  $title $($_.Exception.Message)"
        }finally{
            if($expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Expanded){$expand.Collapse()}
        }
        [void](Wait-For {$expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Collapsed} "$title closed" 2300)
    }
    $after=@(1..5|ForEach-Object {$slides[$_].Current.ItemStatus})
    Assert-Step (($status -join '|') -eq ($after -join '|')) 'Heading navigation left the first five cues unchanged'
    if($failures.Count){throw ($failures -join ', ')}
}
function Test-ToolbarOptions($window,[string]$theme){
    $status=Get-OpeningSlides $window
    $before=$status[1].Current.ItemStatus
    Invoke-Button $window 'More'
    foreach($name in 'Living backgrounds…','Library manager…','Team and scheduling…','Keyboard shortcuts…'){
        $item=Wait-For {Get-OperatorItem $name} "$theme More > $name" 3800
        Write-Control "$theme More" $item
        Assert-Step ($item.Current.IsEnabled -and !$item.Current.IsOffscreen) "$theme More opens $name"
    }
    if($theme -eq 'Classic'){
        $plan=Wait-For {Get-OperatorItem 'Plan this service…'} 'Plan in More'
        $settings=Wait-For {Get-OperatorItem 'Workspace preferences…'} 'Settings in More'
        Write-Control 'Classic More' $plan
        Write-Control 'Classic More' $settings
        Assert-Step ($plan.Current.AcceleratorKey -eq 'Ctrl+P' -and $settings.Current.AcceleratorKey -eq 'Ctrl+,') 'Classic More keeps Plan and Settings shortcuts'
        $settings.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
        $dialog=Wait-For {Get-PreferenceWindow} 'Classic More > Settings' 5500
    }else{
        # Both shortcuts are top-level buttons on Pax.
        $plan=Get-Button $window 'Plan'
        Assert-Step ($plan.Current.IsEnabled -and !$plan.Current.IsOffscreen) 'Pax exposes Plan on the toolbar'
        $settings=Get-Button $window 'Settings'
        $settings.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
        $dialog=Wait-For {Get-PreferenceWindow} 'Pax Settings' 5500
    }
    Assert-Step ($dialog.Current.ProcessId -eq $process.Id) "$theme Settings stays in the same process"
    $shown=Get-NamedControl $dialog 'Operator theme' ([ControlType]::List)
    $chosen=Get-NamedControl $shown $theme ([ControlType]::ListItem)
    Assert-Step ($chosen.GetCurrentPattern([SelectionItemPattern]::Pattern).Current.IsSelected) "$theme option is selected"
    Press-PreferenceButton $dialog 'Cancel'
    [void](Wait-For {!(Get-PreferenceWindow)} 'Close preferences')
    Assert-Step ($before -eq $status[1].Current.ItemStatus) "$theme Settings leaves the first cue unchanged"
}
function Test-NativeMenu($window,[string]$theme){
    $slides=Wait-For {Get-OpeningSlides $window} 'opening Sunday rehearsal slides'
    $card=$slides[1]
    $status=@(1..5|ForEach-Object {$slides[$_].Current.ItemStatus})
    $handle=[IntPtr]$window.Current.NativeWindowHandle
    $originalHelp=$card.Current.HelpText
    $card.SetFocus()
    [void](Wait-For {$card.Current.HasKeyboardFocus} 'focus on the first slide')
    [RehearsalWindows]::Key($handle,$process.Id,93)
    $look=Wait-For {Get-OperatorItem 'Appearance'} 'slide menu from Menu key'
    Write-Control "$theme slide menu" $look
    $expand=$look.GetCurrentPattern([ExpandCollapsePattern]::Pattern)
    Assert-Step ($expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Collapsed) 'Menu opened with Appearance closed'
    $atAppearance={ $look.Current.HasKeyboardFocus -or ($card.Current.HasKeyboardFocus -and $card.Current.HelpText -eq 'Appearance') }
    # Stay on the safe navigation path. There is no Enter or Space here.
    for($i=0;$i -lt 6 -and !(& $atAppearance);$i++){
        [RehearsalWindows]::Key($handle,$process.Id,40)
        Start-Sleep -Milliseconds 140
    }
    Assert-Step (& $atAppearance) 'Down selected Appearance'
    [RehearsalWindows]::Key($handle,$process.Id,39)
    [void](Wait-For {$expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Expanded} 'Right opened Appearance')
    Start-Sleep -Milliseconds 650
    Assert-Step ($expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Expanded) 'Appearance stayed expanded for 650 ms'
    $copy=Wait-For {Get-OperatorItem 'Copy look'} 'visible Copy look command'
    Write-Control "$theme Appearance" $copy
    [RehearsalWindows]::Key($handle,$process.Id,37)
    [void](Wait-For {(& $atAppearance) -and $expand.Current.ExpandCollapseState -eq [ExpandCollapseState]::Collapsed} 'Left restored the parent')
    [RehearsalWindows]::Key($handle,$process.Id,27)
    [void](Wait-For {$card.Current.HasKeyboardFocus -and $card.Current.HelpText -eq $originalHelp -and !(Get-OperatorItem 'Appearance')} 'Escape returned to the same slide')
    [RehearsalWindows]::SlideMenu($handle,$process.Id)
    $again=Wait-For {Get-OperatorItem 'Appearance'} 'Shift+F10 reopened the slide menu'
    Write-Control "$theme Shift+F10" $again
    [RehearsalWindows]::Key($handle,$process.Id,27)
    [void](Wait-For {$card.Current.HasKeyboardFocus -and !(Get-OperatorItem 'Appearance')} 'Escape after Shift+F10')
    Write-Result 'PASS  Shift+F10 opened the same slide menu'
    $after=@(1..5|ForEach-Object {$slides[$_].Current.ItemStatus})
    Assert-Step (($status -join '|') -eq ($after -join '|')) 'The first five cue states stayed unchanged'
    Write-Result "PASS  $theme slide menu keyboard navigation and focus return"
    Test-ToolbarOptions $window $theme
}
function Open-CaptureGuide($window){
    Invoke-Button $window 'Capture'
    $action=Wait-For {Get-OperatorItem 'Start streaming…'} 'Capture menu'
    Write-Control 'Capture' $action
    $action.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
}
function Test-NativeEncoder($window,[string]$theme){
    $path=Join-Path $pref 'stream-encoder.config'
    Open-CaptureGuide $window
    $guide=Wait-For {Get-OperatorPopup 'Set up streaming'} 'guide from Start streaming'
    $browse=Wait-For {Get-Button $guide 'Browse…'} 'encoder browser'
    $check=Get-Button $guide 'Check encoder'
    $help=Get-Button $guide 'Open ffmpeg.org'
    $go=Get-Button $guide 'Continue'
    foreach($item in @($browse,$check,$help,$go)){Write-Control 'First-use guide' $item}
    Assert-Step ($browse.Current.IsEnabled -and $help.Current.IsEnabled -and !$check.Current.IsEnabled -and !$go.Current.IsEnabled) 'Start streaming explained setup and blocked continuation without a selected encoder'
    Invoke-Button $guide 'Cancel'
    [void](Wait-For {!(Get-OperatorPopup 'Set up streaming')} 'cancel from Capture')
    Assert-Step (!(Test-Path -LiteralPath $path)) 'Cancelled setup saved no encoder'
    $options=Open-Preferences $window $theme -Rail:($theme -eq "Pax")
    $dialog=$options.Dialog
    $tab=Wait-For {Get-NamedControl $dialog 'Capture settings' ([ControlType]::TabItem)} 'Capture settings'
    $tab.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
    Invoke-Button $dialog 'Set up streaming'
    $guide=Wait-For {Get-OperatorPopup 'Set up streaming'} 'streaming settings guide'
    $use=Wait-For {Get-Button $guide 'Use encoder'} 'Use encoder'
    Assert-Step (!$use.Current.IsEnabled) 'Capture settings requires a successful check'
    if($EncoderPath){
        Invoke-Button $guide 'Browse…'
        $picker=Wait-For {Get-OperatorPopup 'Select ffmpeg.exe'} 'private Windows file picker'
        $handle=[IntPtr]$picker.Current.NativeWindowHandle
        Assert-Step ([RehearsalWindows]::Windows($process.Id) -contains $handle) 'File picker belongs to this test process'
        [void](Wait-For {$picker.Current.IsEnabled} 'accessible local folder in the Windows file picker' 4000)
        [void](Wait-For {[RehearsalWindows]::SelectEncoderFile($handle,$process.Id,$EncoderPath)} 'pre-filled filename in the private encoder picker' 6000)
        [RehearsalWindows]::ConfirmPicker($handle,[IntPtr]::Zero,$process.Id)
        $check=Wait-For {
            $b=Get-Button $guide 'Check encoder'
            if($b -and $b.Current.IsEnabled){$b}
        } 'Browse selected the external encoder'
        Write-Control 'Before probe' $check
        Assert-Step (!$use.Current.IsEnabled -and !(Test-Path -LiteralPath $path)) 'Browse alone did not authorize an encoder'
        Invoke-Button $guide 'Check encoder'
        [void](Wait-For {$use.Current.IsEnabled} 'offline encoder approval' 19000)
        Write-Control 'After probe' $use
        Assert-Step (!(Test-Path -LiteralPath $path)) 'Offline success still awaits Use encoder'
        Invoke-Button $guide 'Use encoder'
        [void](Wait-For {(Test-Path -LiteralPath $path) -and !(Get-OperatorPopup 'Set up streaming')} 'local encoder approval')
        $bytes=[IO.File]::ReadAllBytes($path)
        Assert-Step ($bytes.Length -gt 64 -and ![Text.Encoding]::UTF8.GetString($bytes).Contains('ffmpeg.exe')) 'Saved selection is protected'
    }else{
        Invoke-Button $guide 'Cancel'
        [void](Wait-For {!(Get-OperatorPopup 'Set up streaming')} 'cancel from Settings')
    }
    Invoke-Button $dialog 'Apply'
    [void](Wait-For {!(Get-PreferenceWindow)} 'preferences close')
    if(!$EncoderPath){return $window}
    Close-Desk $window
    $window=Start-Desk 'PaxCue*'
    Assert-OperatorLayout $window $theme 'Encoder restart'
    Open-CaptureGuide $window
    $stream=Wait-For {Get-OperatorPopup 'Live stream'} 'Live stream after restart'
    $change=Wait-For {
        $b=Get-Button $stream 'Change encoder…'
        if($b -and $b.Current.IsEnabled){$b}
    } 'encoder recheck on restart' 19000
    $publish=Get-Button $stream 'Start stream'
    $arm=Get-Button $stream 'Keep ready for slides'
    foreach($item in @($change,$publish,$arm)){Write-Control 'Saved external encoder' $item}
    $description=$stream.FindAll([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Text))
    $status=@($description|Where-Object {$_.Current.Name -like 'FFmpeg is ready*RTMP*RTMPS*SRT*'})
    Assert-Step ($status.Count -gt 0 -and !$arm.Current.IsEnabled -and !$publish.Current.IsEnabled) 'Saved external file rechecked after launch. No destination, arm and publish both disabled'
    Invoke-Button $stream 'Cancel'
    [void](Wait-For {!(Get-OperatorPopup 'Live stream')} 'stream form closed')
    return $window
}
function Assert-ControllerListener($window,[int]$enabledPort,[string]$phase) {
    # Ask Windows only for listeners owned by this verified disposable app.
    # Looking at the kernel endpoint also catches an accidental wildcard bind.
    $appId=$process.Id
    Assert-Step ($window.Current.ProcessId -eq $appId -and !$process.HasExited) "$phase is the isolated app"
    $listeners=@(Get-CimInstance -Namespace root/standardcimv2 -ClassName MSFT_NetTCPConnection -Filter "OwningProcess = $appId AND State = 2")
    if(!$enabledPort){
        Assert-Step ($listeners.Count -eq 0) "$phase has no listening TCP sockets"
        return
    }
    Assert-Step ($listeners.Count -eq 1 -and $listeners[0].LocalAddress -eq '127.0.0.1' -and $listeners[0].LocalPort -eq $enabledPort) "$phase listens only on 127.0.0.1, port $enabledPort"
    $options=[Net.Http.HttpClientHandler]::new()
    $options.UseProxy=$false
    $options.AllowAutoRedirect=$false
    $client=[Net.Http.HttpClient]::new($options)
    try {
        $client.Timeout=[TimeSpan]::FromSeconds(5)
        $reply=$client.GetStringAsync("http://127.0.0.1:$enabledPort/version").GetAwaiter().GetResult()|ConvertFrom-Json
        Assert-Step ($reply.api_version -eq 'v1') "$phase serves the local controller"
    }finally{$client.Dispose()}
}
function Test-NativeController($window,[string]$theme) {
    $file=Join-Path $pref 'session.json'
    function Save-ControllerFixture($profile){
        $profile|ConvertTo-Json -Depth 70|Set-Content -LiteralPath $file -Encoding utf8NoBOM
    }
    function Read-ControllerFixture {Get-Content -Raw -LiteralPath $file|ConvertFrom-Json -AsHashtable -Depth 70}
    function Get-TestLoopbackPort {
        $held=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
        try{$held.Start();return $held.LocalEndpoint.Port}finally{$held.Dispose()}
    }
    Assert-ControllerListener $window 0 'New profile'
    Close-Desk $window
    # Simulate a saved profile from an earlier version. It must remain
    # available to the operator without hosting any service on the network.
    $saved=Read-ControllerFixture
    $saved.Network=@{Address='192.168.80.10';Port=(Get-TestLoopbackPort);Only='192.168.80.12'}
    Save-ControllerFixture $saved
    $window=Start-Desk 'PaxCue*'
    Assert-OperatorLayout $window $theme 'Inactive controller restart'
    Assert-ControllerListener $window 0 'Profile with a saved LAN address and peer'
    Close-Desk $window
    $saved=Read-ControllerFixture
    Assert-Step ($saved.Network.Address -eq '192.168.80.10' -and $saved.Network.Only -eq '192.168.80.12') 'Inactive network profile preserved until operator decision'
    $port=Get-TestLoopbackPort
    $saved.Network=@{Address='';Port=$port;Only=''}
    Save-ControllerFixture $saved
    $window=Start-Desk 'PaxCue*'
    Assert-OperatorLayout $window $theme 'Local controller restart'
    Assert-ControllerListener $window $port 'Remembered local access'
    Close-Desk $window
    $saved=Read-ControllerFixture
    Assert-Step ($saved.Network.Port -eq $port -and !$saved.Network.Address -and !$saved.Network.Only) 'Saved local profile has no network address or peer'
    $saved.Network=$null
    Save-ControllerFixture $saved
    $window=Start-Desk 'PaxCue*'
    Assert-ControllerListener $window 0 'Restart with local access turned off'
    return $window
}
function Test-OperatorWindow {
    $theme=if($Classic){'Classic'}else{'Pax'}
    $env:PATH="$env:SystemRoot\System32;$env:SystemRoot;$env:SystemRoot\System32\WindowsPowerShell\v1.0"
    if($EncoderPath){
        if($OperatorCheck -ne 'native-encoder' -or (Split-Path $EncoderPath -Leaf) -ine 'ffmpeg.exe' -or
            (Get-FileHash -LiteralPath $EncoderPath).Hash -ne 'ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07'){
            throw 'Use the independently reviewed synthetic test encoder.'
        }
    }
    [void][IO.Directory]::CreateDirectory($pref)
    @{Version=1;Theme=$theme;SetupComplete=$true;NextBar=$true;HideMedia=$true}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $pref 'session.json') -Encoding utf8NoBOM
    $window=Start-Desk 'PaxCue*'
    Assert-OperatorLayout $window $theme 'Native launcher'
    if($OperatorCheck -eq 'native-controller'){$window=Test-NativeController $window $theme}
    elseif($OperatorCheck -eq 'native-menu'){Test-NativeMenu $window $theme}
    elseif($OperatorCheck -eq 'native-headings'){Test-DeskHeadings $window $theme}
    else{$window=Test-NativeEncoder $window $theme}
    foreach($name in 'Stage','Audience'){
        $toggle=Get-Button $window $name
        Assert-Step ($toggle.Current.ItemStatus -eq 'Off') "$name stayed off"
    }
    Close-Desk $window
    Assert-Step (!(Test-Path -LiteralPath (Join-Path $App 'Logs\unexpected-errors.txt'))) 'No unexpected errors'
}
