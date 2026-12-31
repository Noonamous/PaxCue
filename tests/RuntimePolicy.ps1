#Requires -Version 7.2
# Inspect the publish output and both forms of the portable package. A matching
# hash alone cannot catch an SDK default or an incorrectly restored project.
function Assert-PaxCueRuntimeConfig {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][ValidateSet('PaxCue','PaxCue.Worker')][string]$Name,
        [Parameter(Mandatory)][string]$Text
    )
    $doc=$null
    try {
        # Enumerate before reading the values so a duplicate or a per-framework
        # override cannot hide a weaker policy. Treat unexpected SDK changes as
        # a packaging review, including old applyPatches / rollForward settings.
        $doc=[System.Text.Json.JsonDocument]::Parse($Text)
        $top=@($doc.RootElement.EnumerateObject())
        if($top.Count -ne 1 -or $top[0].Name -cne 'runtimeOptions'){throw 'Expected runtimeOptions'}
        $options=$top[0].Value
        $allowed=@('tfm','frameworks','rollForward','configProperties')
        $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach($field in $options.EnumerateObject()){
            if($field.Name -cnotin $allowed -or !$seen.Add($field.Name)){throw 'Unexpected or repeated runtime option'}
        }
        if($options.GetProperty('tfm').GetString() -cne 'net10.0' -or
           $options.GetProperty('rollForward').GetString() -cne 'LatestPatch'){
            throw 'Expected net10.0 and LatestPatch'
        }
        $pair=@($options.GetProperty('frameworks').EnumerateArray())
        if($pair.Count -ne 2){throw 'Expected Core and Desktop'}
        $names=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach($framework in $pair){
            if(@($framework.EnumerateObject()).Count -ne 2){throw 'Unexpected framework options'}
            $id=$framework.GetProperty('name').GetString()
            if($id -cnotin 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App' -or !$names.Add($id)){
                throw 'Unexpected or duplicate framework'
            }
            if($framework.GetProperty('version').GetString() -cne '10.0.16'){
                throw 'Expected the stable 10.0.16 minimum on both frameworks'
            }
        }
    } catch {
        throw "Runtime policy rejected $Name.runtimeconfig.json. $($_.Exception.Message)"
    } finally {
        if($null -ne $doc){$doc.Dispose()}
    }
}
