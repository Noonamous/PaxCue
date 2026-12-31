# Dot-sourced by Native.ps1 after it verifies a private test desktop.
using namespace System.Windows.Automation

function Find-SetupDialog([string]$caption) {
    foreach($handle in [RehearsalWindows]::Windows($process.Id)){
        $candidate=[AutomationElement]::FromHandle($handle)
        if($candidate.Current.Name -eq $caption){return $candidate}
    }
}
function Assert-SetupDesk($window,[string]$theme,[string]$language) {
    $file=if($language -eq 'es'){'Archivo'}else{'File'}
    $off=if($language -eq 'es'){'Apagado'}else{'Off'}
    $menu=Wait-For {Get-NamedControl $window $file ([ControlType]::MenuItem)} "$file menu after setup"
    Write-Control $theme $menu
    $settings=Get-Button $window $(if($language -eq 'es'){'Ajustes'}else{'Settings'})
    $pax=$null -ne $settings -and $settings.Current.AcceleratorKey -eq 'Ctrl+,'
    Assert-Step ($pax -eq ($theme -eq 'Pax')) "Actual $theme workspace controls with the $file menu"
    # Classic keeps English automation labels for its toolbar. The Pax view localizes them.
    $outputs=if($language -eq 'es' -and $theme -eq 'Pax'){'Público','Escenario'}else{'Audience','Stage'}
    foreach($target in $outputs){
        $button=Wait-For {Get-Button $window $target} "Output switch for $target"
        Write-Control $theme $button
        Assert-Step ($button.Current.ItemStatus -eq $off) "Output $target is $off"
    }
    $cards=$window.FindAll([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::ClassNameProperty,'SlideCue'))
    Assert-Step ($cards.Count -ge 5 -and $cards[0].Current.ItemStatus -in 'Next','Siguiente') 'First slide ready to take'
    Assert-Step (!(Find-Window 'PaxCue setup') -and [RehearsalWindows]::Windows().Count -eq 1) 'One desk, no setup loop'
}
function Test-SetupActivation([string]$case) {
    $chosen=Join-Path $App 'Test shows\Sunday rehearsal'
    # Most cases start in a folder with no settings, which must open in Classic.
    # The others start from a saved Pax choice whose setup was never finished.
    $seeded=$case -in 'Classic','Import','Chart','PaxSkip','PaxClose','Retry'
    $leave=$case -in 'Skip','Close','PaxSkip','PaxClose'
    $from=if($seeded){'Pax'}else{'Classic'}
    $to=if($case -in 'Pax','Combined','New','Skip','Close'){'Pax'}else{'Classic'}
    $language=if($leave -or $case -in 'Language','Combined'){'es'}else{''}
    $restart=!$leave -and $case -ne 'Unchanged'
    $finish='Open rehearsal'
    $session=Join-Path $pref 'session.json'
    if($seeded){
        [IO.Directory]::CreateDirectory($pref)|Out-Null
        @{Version=1;Theme=$from;SetupComplete=$false}|ConvertTo-Json|Set-Content -LiteralPath $session -Encoding utf8NoBOM
    }
    $setup=Start-Desk 'PaxCue setup'
    $initial=$process
    $list=Wait-For {Get-NamedControl $setup 'Operator theme' ([ControlType]::List)} 'theme options at startup'
    $options=@{Dialog=$setup}
    foreach($name in 'Classic','Pax'){
        $option=Wait-For {Get-NamedControl $list $name ([ControlType]::ListItem)} "$name on the first page"
        Write-Control 'Initial setup' $option
        $selected=$option.GetCurrentPattern([SelectionItemPattern]::Pattern).Current.IsSelected
        Assert-Step ($selected -eq ($name -eq $from)) "$name starts selected = $selected"
        $options[$name]=$option
    }
    $languages=Wait-For {Get-NamedControl $setup 'Language' ([ControlType]::ComboBox)} 'language on the first page'
    Write-Control 'Initial setup' $languages
    if($from -ne $to){Choose-Theme $options $from $to}
    if($language -eq 'es'){
        $languages.SetFocus()
        [void](Wait-For {$languages.Current.HasKeyboardFocus} 'language keyboard focus')
        Press-LocalKey $setup 40
        [void](Wait-For {Get-Button $setup 'Comenzar'} 'Spanish setup preview')
        $finish='Abrir ensayo'
        Write-Result 'PASS  The wizard switched language before saving the profile'
    }
    $labels=if($language -eq 'es'){
        @('Omitir configuración','Comenzar','Examinar…','Carpeta de presentaciones','Elige una carpeta de presentaciones','Siguiente','Actualizar pantallas','Probar la siguiente señal')
    }else{
        @('Skip setup','Get started','Browse…','Default show folder','Choose a show folder','Next','Refresh displays','Try next cue')
    }
    if($case -eq 'Combined'){Save-ClientWindow $setup 'choices'}
    if($leave){
        # Neither Skip setup nor closing the window may keep the draft theme or language.
        if($case -in 'Skip','PaxSkip'){Invoke-Button $setup $labels[0]}
        elseif(![RehearsalWindows]::Close([IntPtr]$setup.Current.NativeWindowHandle,$process.Id)){throw 'Could not close setup'}
        $language='';$to=$from
    }elseif($case -eq 'Import'){
        Invoke-Button $setup 'Import from ProPresenter…'
    }else{
        Invoke-Button $setup $labels[1]
        $browse=Wait-For {Get-Button $setup $labels[2]} 'folder browser'
        Write-Control 'Workspace' $browse
        $field=Wait-For {Get-NamedControl $setup $labels[3] ([ControlType]::Edit)} 'show folder field'
        Write-Control 'Workspace' $field
        $buttonBounds=$browse.Current.BoundingRectangle
        $fieldBounds=$field.Current.BoundingRectangle
        Assert-Step ($browse.Current.IsEnabled -and $buttonBounds.Left -ge $fieldBounds.Right -and
            [math]::Abs($buttonBounds.Top-$fieldBounds.Top) -le 1 -and
            [math]::Abs($buttonBounds.Height-$fieldBounds.Height) -le 1) 'Browse is available and aligned with the show folder field'
        if($case -eq 'Combined'){
            [void][IO.Directory]::CreateDirectory($chosen)
            $value=$field.GetCurrentPattern([ValuePattern]::Pattern)
            $value.SetValue((Split-Path -Parent $chosen))
            Invoke-Button $setup $labels[2]
            # Only act on the system dialog if its HWND belongs to this exact
            # process on the private desktop. Never search the desktop root.
            $picker=Wait-For {Find-SetupDialog $labels[4]} 'private folder chooser'
            $handle=[IntPtr]$picker.Current.NativeWindowHandle
            Assert-Step ([RehearsalWindows]::Windows($process.Id) -contains $handle) 'Folder chooser is on the private desktop'
            try {
                $folder=Wait-For {Get-NamedControl $picker (Split-Path -Leaf $chosen) ([ControlType]::ListItem)} 'disposable show folder'
                $folder.GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
                [void](Wait-For {$folder.GetCurrentPattern([SelectionItemPattern]::Pattern).Current.IsSelected} 'selected show folder')
                $confirm=[OrCondition]::new([PropertyCondition]::new([AutomationElement]::NameProperty,'Select Folder'),
                    [PropertyCondition]::new([AutomationElement]::NameProperty,'Select folder'),
                    [PropertyCondition]::new([AutomationElement]::AutomationIdProperty,'1'))
                $select=Wait-For {$picker.FindFirst([TreeScope]::Descendants,$confirm)} 'Select Folder button'
                Write-Control 'Folder selection' $select
                $invoke=$null
                if($select.TryGetCurrentPattern([InvokePattern]::Pattern,[ref]$invoke)){$invoke.Invoke()}
                else{[RehearsalWindows]::ConfirmPicker($handle,[IntPtr]$select.Current.NativeWindowHandle,$process.Id)}
                [void](Wait-For {$value.Current.Value -eq $chosen} 'selected folder in setup')
                Assert-Step ($setup.Current.IsEnabled) 'Browse populated the setup field with the selected subfolder'
            }finally{
                if([RehearsalWindows]::Windows($process.Id) -contains $handle){[void][RehearsalWindows]::Close($handle,$process.Id)}
            }
        }
        if($case -eq 'Combined'){Save-ClientWindow $setup 'workspace'}
        Invoke-Button $setup $labels[5]
        [void](Wait-For {Get-Button $setup $labels[6]} 'display choices')
        if($case -eq 'Combined'){
            $roles=$setup.FindAll([TreeScope]::Descendants,[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::ComboBox))
            foreach($role in $roles){
                if($role.Current.Name -notmatch '^Función de (Pantalla [0-9]+)$'){continue}
                $name='Probar '+$Matches[1]+' durante cinco segundos'
                $test=Wait-For {Get-Button $setup $name} $name
                Write-Control 'Displays' $role
                Write-Control 'Displays' $test
                $left=$role.Current.BoundingRectangle;$right=$test.Current.BoundingRectangle
                Assert-Step ([math]::Abs($left.Top-$right.Top) -le 1 -and
                    [math]::Abs($left.Height-$right.Height) -le 1 -and
                    $left.Right -le $right.Left) 'Display role and test button align without overlap'
            }
            Save-ClientWindow $setup 'displays'
        }
        Invoke-Button $setup $labels[5]
        [void](Wait-For {Get-Button $setup $labels[7]} 'stage choices')
        if($case -eq 'Combined'){Save-ClientWindow $setup 'stage'}
        Invoke-Button $setup $labels[5]
        [void](Wait-For {Get-Button $setup $finish} 'finish setup')
        if($case -eq 'Combined'){Save-ClientWindow $setup 'summary'}
        if($case -eq 'Retry'){
            # A write failure must leave the wizard open and the old profile intact.
            $hash=(Get-FileHash -LiteralPath $session).Hash
            $lock=[IO.File]::Open($session,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
            try {
                $text=[PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Text)
                $before=@($setup.FindAll([TreeScope]::Descendants,$text)|ForEach-Object {$_.Current.Name})
                Invoke-Button $setup $finish
                $notice=Wait-For {
                    foreach($label in $setup.FindAll([TreeScope]::Descendants,$text)){
                        if($label.Current.Name -and !$label.Current.IsOffscreen -and $label.Current.Name -notin $before){return $label}
                    }
                } 'visible save error'
                Write-Control 'Save error' $notice
                Assert-Step (!$initial.HasExited -and (Get-FileHash -LiteralPath $session).Hash -eq $hash) 'No restart or lost settings on a failed save'
            }finally{$lock.Dispose()}
        }
        if($case -eq 'New'){Invoke-Button $setup 'New presentation…'}
        elseif($case -eq 'Chart'){Invoke-Button $setup 'Import a chart…'}
        else{Invoke-Button $setup $finish}
    }
    [void](Wait-For {!(Find-Window 'PaxCue setup') -and (Test-Path -LiteralPath $session)} 'saved settings and closed wizard')
    if($restart){
        [void](Wait-For {$initial.HasExited} 'original desk to exit' 15000)
        Assert-Step ($initial.ExitCode -eq 0) 'Original process closed normally'
    }
    $window=Wait-For {Find-Window 'PaxCue*|*'} 'standby desk' 30000
    $current=[Diagnostics.Process]::GetProcessById($window.Current.ProcessId)
    [void]$current.Handle
    Assert-Step ($current.Modules.FileName -contains (Join-Path $App 'Release\PaxCue.dll')) 'The same application binary opened'
    $script:process=$current
    Assert-Step (($initial.Id -ne $current.Id) -eq $restart) "Expected restart = $restart, PID $($initial.Id) to $($current.Id)"
    $saved=Get-Content -LiteralPath $session -Raw|ConvertFrom-Json
    Assert-Step ($saved.SetupComplete -eq $true -and $saved.Theme -eq $to -and $saved.Language -eq $language) "Saved $to theme and language '$language'"
    if($case -eq 'Combined'){Assert-Step ($saved.WorkspaceFolder -eq $chosen) 'The selected show folder survived the restart'}
    if($case -eq 'Chart'){
        # Identify the native file picker by its class only. Do not enumerate
        # the contents of the picker or select an actual file.
        $picker=Wait-For {
            foreach($handle in [RehearsalWindows]::Windows($current.Id)){
                if([AutomationElement]::FromHandle($handle).Current.ClassName -eq '#32770'){return $handle}
            }
        } 'native chart picker'
        Assert-Step ([RehearsalWindows]::Close($picker,$current.Id)) 'Chart picker opened in the new desk and was cancelled'
        [void](Wait-For {$window.Current.IsEnabled} 'cancelled picker')
    }
    if($case -in 'New','Import'){
        $title=if($case -eq 'New'){'New song or presentation'}else{'Import from ProPresenter'}
        $dialog=Wait-For {Find-SetupDialog $title} $title
        Assert-Step ($dialog.Current.ProcessId -eq $current.Id) "$title opened in the new desk"
        Save-ClientWindow $dialog 'continued'
        if(![RehearsalWindows]::Close([IntPtr]$dialog.Current.NativeWindowHandle,$current.Id)){throw "Could not close $title"}
        [void](Wait-For {$window.Current.IsEnabled} 'dismissed optional dialog')
    }
    Assert-SetupDesk $window $to $language
    Save-ClientWindow $window 'standby'
    Close-Desk $window
    if($leave -or $case -in 'Combined','New'){
        $window=Start-Desk 'PaxCue*|*'
        [void](Wait-For {$window.Current.IsEnabled} 'standby on the next normal launch')
        Assert-SetupDesk $window $to $language
        Close-Desk $window
    }
    foreach($path in 'Preferences\in-use.lock','Preferences\open-service.json','Logs\unexpected-errors.txt'){
        Assert-Step (!(Test-Path -LiteralPath (Join-Path $App $path))) "Clean exit without $path"
    }
}
