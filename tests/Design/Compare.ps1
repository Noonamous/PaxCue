#Requires -Version 7.2
# Compare unmodified design-desk evidence directories from the same Windows computer.
# Run once with the Pax default, once with -Classic. -Baseline is an optional third
# design-desk run from the original code with only this test harness attached.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Pax,
    [Parameter(Mandatory)][string]$Classic,
    [string]$Baseline,
    [string]$Report
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
if(!$IsWindows){throw 'Use Windows PowerShell 7.'}
if($Report -and (Test-Path -LiteralPath $Report)){throw 'Use a fresh comparison report path.'}
Add-Type -AssemblyName System.Drawing

function Get-RegionHash([string]$path,[int]$left,[int]$top,[int]$width,[int]$height) {
    $picture=[Drawing.Bitmap]::new($path)
    try {
        $rectangle=[Drawing.Rectangle]::new($left,$top,$width,$height)
        $data=$picture.LockBits($rectangle,[Drawing.Imaging.ImageLockMode]::ReadOnly,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $row=[byte[]]::new($width*4)
            $hash=[Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
            try {
                for($i=0;$i -lt $height;$i++){
                    $address=[IntPtr]::Add($data.Scan0,($i*$data.Stride))
                    [Runtime.InteropServices.Marshal]::Copy($address,$row,0,$row.Length)
                    $hash.AppendData($row)
                }
                [Convert]::ToHexString($hash.GetHashAndReset())
            }finally{$hash.Dispose()}
        }finally{$picture.UnlockBits($data)}
    }finally{$picture.Dispose()}
}
function Get-Evidence([string]$folder) {
    $root=(Resolve-Path -LiteralPath $folder).Path
    if((Get-Content -LiteralPath (Join-Path $root 'quick.txt') -Raw) -notmatch 'checks passed'){
        throw "Missing successful design rehearsal in $root"
    }
    $history=Import-Csv -LiteralPath (Join-Path $root 'captures.tsv') -Delimiter ([char]9)
    $take=$history|Where-Object View -eq 'arrangement-transition'
    if($take.Width -ne 1520 -or $take.Height -ne 900 -or $take.Slide -ne 5 -or ($history|Where-Object Outputs -ne 0)){
        throw "The reference capture is not the isolated verse-to-chorus transition at 1520 x 900 in $root"
    }
    $colors=Import-Csv -LiteralPath (Join-Path $root 'group-colors.tsv') -Delimiter ([char]9)
    $samples=@($colors | Where-Object {[int]$_.MatchingPixels -ge 48})
    [ordered]@{
        'Workspace file'=(Get-FileHash -LiteralPath (Join-Path $root 'Sunday gathering.presenter.json')).Hash
        'Audience PNG'=(Get-FileHash -LiteralPath (Join-Path $root 'audience.png')).Hash
        # The bottom 124 rows include the Windows wall clock, which changes between runs.
        'Stage 1920 x 956 above clock'=Get-RegionHash (Join-Path $root 'stage.png') 0 0 1920 956
        'Arrangement editor PNG'=(Get-FileHash -LiteralPath (Join-Path $root 'arrangement-editor.png')).Hash
        'Classic strip at 1520 x 900'=Get-RegionHash (Join-Path $root 'arrangement-transition.png') 260 119 885 70
        'Exact RGB samples'=$samples.Count
    }
}
$new=Get-Evidence $Pax
$old=Get-Evidence $Classic
$original=if($Baseline){Get-Evidence $Baseline}else{@{}}
$failed=0
$rows=foreach($field in $new.Keys){
    if($field -eq 'Exact RGB samples'){
        $ok=$new[$field] -eq 21
        $rule='21 Pax controls retain their authored RGB'
    }elseif($field -like 'Arrangement*' -or $field -like 'Classic*'){
        if(!$Baseline){continue}
        $ok=$old[$field] -eq $original[$field]
        $rule='Classic matches baseline'
    }else{
        $ok=$new[$field] -eq $old[$field] -and (!$Baseline -or $old[$field] -eq $original[$field])
        $rule='Identical between builds'
    }
    if(!$ok){$failed++}
    [pscustomobject]@{
        Check=$field;Rule=$rule;Outcome=$(if($ok){'PASS'}else{'FAIL'})
        Pax=$(if($rule -ne 'Classic matches baseline'){$new[$field]})
        Classic=$(if($field -ne 'Exact RGB samples'){$old[$field]})
        Original=$(if($field -ne 'Exact RGB samples'){$original[$field]})
    }
}
# Classic uses the original mixed fills and orange live strip. Compare
# the actual pixels of each marker to the unmodified build. The two
# themes must also agree on the source, role, section and visit order.
if($Baseline){
    function Get-Samples([string]$folder) {
        Import-Csv -LiteralPath (Join-Path $folder 'group-colors.tsv') -Delimiter ([char]9)
    }
    function Get-SamplePixels([string]$folder,$sample){
        if($sample.View -notin 'arrangement-transition','arrangement-editor'){throw 'Unexpected view in the color report.'}
        $png=(Resolve-Path -LiteralPath (Join-Path $folder ($sample.View+'.png'))).Path
        Get-RegionHash $png $sample.Left $sample.Top $sample.Width $sample.Height
    }
    $extraRoles=@('Live transport','Next transport','Next preview')
    $paxMarks=@(Get-Samples $Pax|Where-Object Role -NotIn $extraRoles)
    $paxExtra=@(Get-Samples $Pax|Where-Object Role -In $extraRoles)
    $classicMarks=@(Get-Samples $Classic)
    $originalMarks=@(Get-Samples $Baseline)
    if($paxMarks.Count -ne 18 -or $classicMarks.Count -ne 18 -or $originalMarks.Count -ne 18){throw 'Incomplete group and slide palette.'}
    foreach($role in $extraRoles) {
        $marker=@($paxExtra|Where-Object Role -eq $role)
        $baseRole=if($role -like 'Live*'){'Live slide'}else{'Next slide'}
        $cue=@($originalMarks|Where-Object Role -eq $baseRole)
        if($marker.Count -ne 1 -or $cue.Count -ne 1){throw "Missing or duplicate marker for $role."}
        $ok=$marker[0].Group -eq $cue[0].Group -and $marker[0].Source -eq $cue[0].Source -and [int]$marker[0].MatchingPixels -ge 48
        if(!$ok){$failed++}
        $rows+=[pscustomobject]@{
            Check="$role / $($marker[0].Group)"
            Rule='Pax signal matches the original slide section and exact color'
            Outcome=$(if($ok){'PASS'}else{'FAIL'})
            Pax="$($marker[0].Source) in $($marker[0].MatchingPixels) pixels"
            Classic='';Original=$cue[0].Source
        }
    }
    for($i=0;$i -lt 18;$i++){
        $p=$paxMarks[$i];$c=$classicMarks[$i];$b=$originalMarks[$i]
        $unchanged=$true
        foreach($key in 'View','Role','Source','Group'){
            if($p.$key -ne $c.$key -or $b.$key -ne $c.$key){$unchanged=$false}
        }
        $actual=Get-SamplePixels $Classic $c
        $before=Get-SamplePixels $Baseline $b
        $ok=$unchanged -and $actual -eq $before -and [int]$p.MatchingPixels -ge 48
        if(!$ok){$failed++}
        $rows+=[pscustomobject]@{
            Check="$($p.Role) / $($p.Group)"
            Rule='Same section and source color, original Classic pixels, exact Pax color'
            Outcome=$(if($ok){'PASS'}else{'FAIL'})
            Pax="$($p.Source) in $($p.MatchingPixels) pixels"
            Classic=$actual;Original=$before
        }
    }
}
if($Report){$rows|Export-Csv -LiteralPath $Report -Delimiter ([char]9) -Encoding utf8NoBOM}
$rows|Format-Table Check,Outcome,Rule -AutoSize
if($failed){throw "$failed differences detected in the design rehearsal."}
