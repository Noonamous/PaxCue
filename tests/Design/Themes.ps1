# Dot-sourced by Native.ps1 on an isolated desktop. No direct invocation.
using namespace System.Windows.Automation

function Get-PreferenceWindow {
    foreach($handle in [RehearsalWindows]::Windows($process.Id)){
        $candidate=[AutomationElement]::FromHandle($handle)
        if($candidate.Current.Name -eq 'Workspace preferences'){return $candidate}
    }
}
function Get-NamedControl($parent,[string]$name,$type) {
    $match=[AndCondition]::new([PropertyCondition]::new([AutomationElement]::NameProperty,$name),
        [PropertyCondition]::new([AutomationElement]::ControlTypeProperty,$type))
    return $parent.FindFirst([TreeScope]::Descendants,$match)
}
function Assert-OperatorLayout($window,[string]$expected,[string]$phase){
    # Both themes start with the workspace tools across the top. The Pax
    # toolbar has its own Settings button in addition to the File menu.
    $showButton=Wait-For {Get-Button $window 'Show'} 'Show tool'
    $editButton=Wait-For {Get-Button $window 'Edit'} 'Edit tool'
    $view=$showButton.Current.BoundingRectangle
    $edit=$editButton.Current.BoundingRectangle
    $settings=Get-Button $window 'Settings'
    $pax=$null -ne $settings -and $settings.Current.AcceleratorKey -eq 'Ctrl+,'
    $horizontal=[Math]::Abs($view.Top-$edit.Top) -lt 3 -and $edit.Left -gt $view.Left
    Write-Control $phase $showButton
    Write-Control $phase $editButton
    Assert-Step ($horizontal -and $pax -eq ($expected -eq 'Pax')) "$phase shows $expected with the top toolbar"
}
function Open-Preferences($window,[string]$expected,[switch]$Rail){
    if($Rail){
        $source='Settings'
        $settings=Wait-For {Get-Button $window $source} 'Settings on the Pax toolbar'
        Write-Control 'Pax toolbar' $settings
        Assert-Step ($settings.Current.AcceleratorKey -eq 'Ctrl+,' -and $settings.Current.IsEnabled) 'Settings exposes the Ctrl+, accelerator'
        Invoke-Button $window $source
    }else{
        $source='Ctrl+,'
        $focus=Wait-For {Get-Button $window 'Next'} 'transport on the saved desk'
        $focus.SetFocus()
        [RehearsalWindows]::Preferences([IntPtr]$window.Current.NativeWindowHandle,$process.Id)
    }
    $dialog=Wait-For {Get-PreferenceWindow} "Workspace preferences from $source"
    Assert-Step ($dialog.Current.ProcessId -eq $process.Id) "$source opened Workspace preferences in the running desk"
    $list=Wait-For {Get-NamedControl $dialog 'Operator theme' ([ControlType]::List)} 'Operator theme list'
    $options=@{Dialog=$dialog;List=$list}
    foreach($name in 'Classic','Pax'){
        $option=Wait-For {Get-NamedControl $list $name ([ControlType]::ListItem)} "$name option"
        $options[$name]=$option
        Write-Control "Preferences $expected" $option
        $picked=$option.GetCurrentPattern([SelectionItemPattern]::Pattern).Current.IsSelected
        Assert-Step ($picked -eq ($name -eq $expected)) "$name option selected = $picked"
    }
    return $options
}
function Press-LocalKey($dialog,[int]$code){
    if(!$dialog.Current.IsEnabled){throw 'The preferences sheet is disabled.'}
    [RehearsalWindows]::Key([IntPtr]$dialog.Current.NativeWindowHandle,$process.Id,$code)
}
function Press-PreferenceButton($dialog,[string]$name){
    $button=Wait-For {Get-Button $dialog $name} $name
    Write-Control 'Preferences' $button
    if($name -ceq 'Apply'){
        Assert-Step ($button.Current.HelpText -ceq 'Apply preferences') 'Apply exposes the preferences context'
    }
    $button.SetFocus()
    [void](Wait-For {$button.Current.HasKeyboardFocus} "keyboard focus on $name" 2000)
    Press-LocalKey $dialog 32
}
function Choose-Theme($options,[string]$from,[string]$to,[switch]$Reset){
    if($Reset){
        Press-PreferenceButton $options.Dialog 'Reset theme'
    }else{
        $current=$options[$from]
        $current.SetFocus()
        [void](Wait-For {$current.Current.HasKeyboardFocus} "$from keyboard focus" 2000)
        # Use one arrow from the selected row. Merely setting focus on a target list
        # item could select it without exercising the user's keyboard interaction.
        $arrow=if($to -eq 'Pax'){39}else{37}
        Press-LocalKey $options.Dialog $arrow
    }
    [void](Wait-For {$options[$to].GetCurrentPattern([SelectionItemPattern]::Pattern).Current.IsSelected} "$to selected" 4000)
    Write-Result $(if($Reset){"PASS  Reset theme selected $to"}else{"PASS  Arrow key selected $to from $from"})
}
function Read-ThemeSession {
    Get-Content -LiteralPath $sessionPath -Raw | ConvertFrom-Json -AsHashtable -Depth 32
}
function Assert-ThemeFiles([string]$expected,[string]$phase){
    $saved=Read-ThemeSession
    Assert-Step ($saved['Theme'] -eq $expected) "$phase retained the $expected preference"
    Assert-Step ($saved['SetupComplete'] -and $saved['RestoreLast'] -and $saved['NextBar'] -and $saved['HideMedia'] -and
        $saved['Recent'][0]['Path'] -eq $showPath -and $saved['Recent'][0]['Playlist'] -eq $playlistId) "$phase retained the workspace, playlist and operator preferences"
    Assert-Step ((Get-FileHash -LiteralPath $showPath).Hash -eq $fixtureHash) "$phase left the saved show byte-identical"
}
function Test-ToolbarRestart([string]$theme){
    $window=Start-Desk 'PaxCue*Sunday gathering*'
    Assert-OperatorLayout $window $theme "$theme toolbar default"
    $settings=Open-Preferences $window $theme
    $tab=Wait-For {Get-NamedControl $settings.Dialog 'Toolbar' ([ControlType]::TabItem)} 'Toolbar page'
    $tab.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
    $position=Wait-For {Get-NamedControl $settings.Dialog 'Toolbar position' ([ControlType]::List)} 'toolbar position'
    $items=Wait-For {Get-NamedControl $settings.Dialog 'Button order' ([ControlType]::List)} 'command order'
    $edge=if($theme -eq 'Pax'){'Right'}else{'Left'}
    $side=Get-NamedControl $position $edge ([ControlType]::ListItem)
    $side.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
    $edit=Get-NamedControl $items 'Edit' ([ControlType]::ListItem)
    $edit.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
    $edit.SetFocus()
    [void](Wait-For {$edit.Current.HasKeyboardFocus} 'focus on Edit in Button order')
    [RehearsalWindows]::MoveEarlier([IntPtr]$settings.Dialog.Current.NativeWindowHandle,$process.Id)
    [void](Wait-For {
        $edit=Get-NamedControl $items 'Edit' ([ControlType]::ListItem)
        $show=Get-NamedControl $items 'Show' ([ControlType]::ListItem)
        $edit.Current.BoundingRectangle.Left -lt $show.Current.BoundingRectangle.Left
    } 'Ctrl+Left reorders Edit before Show')
    Write-Result "PASS  $theme reordered Edit by keyboard"
    Press-PreferenceButton $settings.Dialog 'Apply'
    [void](Wait-For {!(Get-PreferenceWindow)} 'toolbar applied')
    $property=if($theme -eq 'Pax'){'Toolbar'}else{'ClassicToolbar'}
    foreach($pass in 'Immediate','Restarted'){
        if($pass -eq 'Restarted'){$window=Start-Desk 'PaxCue*Sunday gathering*'}
        $edit=Wait-For {Get-Button $window 'Edit'} 'docked Edit'
        $show=Wait-For {Get-Button $window 'Show'} 'docked Show'
        $one=$edit.Current.BoundingRectangle
        $two=$show.Current.BoundingRectangle
        $bounds=$window.Current.BoundingRectangle
        $correct=if($edge -eq 'Right'){$bounds.Right-$one.Right -lt 60}else{$one.Left-$bounds.Left -lt 60}
        Write-Control "$pass $theme $edge" $edit
        Write-Control "$pass $theme $edge" $show
        Assert-Step ($correct -and [Math]::Abs($one.Left-$two.Left) -lt 3 -and $one.Top -lt $two.Top -and
            $edit.Current.IsEnabled -and $show.Current.IsEnabled) "$pass $theme has Edit before Show on the $edge edge"
        Assert-ThemeFiles $theme "$pass $theme toolbar"
        $config=(Read-ThemeSession)[$property]
        Assert-Step ($config.Position -eq $edge -and ([array]::IndexOf($config.Buttons,'Edit') -lt [array]::IndexOf($config.Buttons,'Show'))) "$pass toolbar stored"
        $slides=Wait-For {Get-OpeningSlides $window} 'first cue after moving commands'
        Assert-Step ($slides[1].Current.ItemStatus -eq 'Next' -and (Get-Button $window 'Audience').Current.ItemStatus -eq 'Off' -and
            (Get-Button $window 'Stage').Current.ItemStatus -eq 'Off') "$pass $theme standby held"
        if($pass -eq 'Immediate'){Close-Desk $window}
    }
    $options=Open-Preferences $window $theme
    $toolbar=Get-NamedControl $options.Dialog 'Toolbar' ([ControlType]::TabItem)
    $toolbar.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
    Press-PreferenceButton $options.Dialog 'Reset toolbar'
    Press-PreferenceButton $options.Dialog 'Apply'
    [void](Wait-For {!(Get-PreferenceWindow)} 'reset toolbar')
    Assert-OperatorLayout $window $theme "$theme toolbar reset"
    Close-Desk $window
    Assert-ThemeFiles $theme "$theme after toolbar reset"
}
function Test-ThemeSelection {
    [void][RehearsalWindows]::CheckedDesktop()
    $sessionPath=Join-Path $pref 'session.json'
    $showPath=Join-Path $App 'Sunday gathering.presenter.json'
    $fixtureHash=(Get-FileHash -LiteralPath $Fixture).Hash
    $playlistId=(Get-Content -LiteralPath $Fixture -Raw | ConvertFrom-Json -Depth 64).Playlists[0].Id

    # Start without any settings, then exercise list navigation and Cancel.
    $setup=Start-Desk 'PaxCue setup'
    Invoke-Button $setup 'Skip setup'
    $window=Wait-For {if(!(Find-Window 'PaxCue setup')){Find-Window 'PaxCue*'}} 'the fresh desk'
    Assert-OperatorLayout $window 'Classic' 'Fresh profile'
    $options=Open-Preferences $window 'Classic'
    Choose-Theme $options 'Classic' 'Pax'
    Press-PreferenceButton $options.Dialog 'Cancel'
    [void](Wait-For {!(Get-PreferenceWindow)} 'preferences cancelled')
    Assert-OperatorLayout $window 'Classic' 'After Cancel'
    Close-Desk $window
    if(Test-Path -LiteralPath $sessionPath){
        Assert-Step ((Read-ThemeSession)['Theme'] -eq 'Classic') 'Cancel did not queue a different theme'
    }

    # Simulate a user upgrading with an existing workspace. This disposable v1 file
    # intentionally has no Theme field. Subsequent changes go through Settings alone.
    [IO.File]::Copy($Fixture,$showPath)
    $legacy=@{Version=1;RestoreLast=$true;SetupComplete=$true;NextBar=$true;HideMedia=$true;
        Recent=@(@{Path=$showPath;Playlist=$playlistId})}
    $legacy|ConvertTo-Json -Depth 6 -Compress|Set-Content -LiteralPath $sessionPath -Encoding utf8NoBOM
    $steps=@(
        @{Start='Classic';End='Pax';Phase='Earlier profile'},
        @{Start='Pax';End='Classic';Phase='First restart'},
        @{Start='Classic';End='Pax';Phase='Second restart'},
        @{Start='Pax';End='Classic';Phase='Reset';Reset=$true},
        @{Start='Classic';End='Classic';Phase='After reset'}
    )
    foreach($step in $steps){
        $start=$step.Start
        $end=$step.End
        $phase=$step.Phase
        $window=Start-Desk 'PaxCue*Sunday gathering*'
        Assert-OperatorLayout $window $start $phase
        $slides=Wait-For {Get-OpeningSlides $window} 'saved service standby'
        Assert-Step ($slides[1].Current.ItemStatus -eq 'Next') "$phase reopened the service in standby"
        if($start -ne $end){
            $options=Open-Preferences $window $start -Rail:($phase -eq 'Reset')
            Choose-Theme $options $start $end -Reset:([bool]$step['Reset'])
            Press-PreferenceButton $options.Dialog 'Apply'
            [void](Wait-For {!(Get-PreferenceWindow)} 'preferences applied')
            Assert-OperatorLayout $window $start "$phase before restart"
            Assert-ThemeFiles $end "$phase after Apply"
        }
        $audience=Get-Button $window 'Audience'
        $stage=Get-Button $window 'Stage'
        Assert-Step ($audience.Current.ItemStatus -eq 'Off' -and $stage.Current.ItemStatus -eq 'Off' -and
            $slides[1].Current.ItemStatus -eq 'Next') "$phase kept the first cue ready and both outputs off"
        Close-Desk $window
        Assert-ThemeFiles $end "$phase after close"
        Assert-Step (!(Test-Path -LiteralPath (Join-Path $pref 'open-service.json'))) "$phase closed without an interrupted service"
    }
    Test-ToolbarRestart 'Classic'
    $window=Start-Desk 'PaxCue*Sunday gathering*'
    $options=Open-Preferences $window 'Classic'
    Choose-Theme $options 'Classic' 'Pax'
    Press-PreferenceButton $options.Dialog 'Apply'
    [void](Wait-For {!(Get-PreferenceWindow)} 'Pax selected')
    Close-Desk $window
    Test-ToolbarRestart 'Pax'
    Assert-Step (!(Test-Path -LiteralPath (Join-Path $App 'Logs\unexpected-errors.txt'))) 'No unexpected errors in either appearance'
}
