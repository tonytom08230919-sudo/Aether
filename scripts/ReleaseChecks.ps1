#requires -Version 7.4
# Sequential release checks. All windows and writable profiles belong to this invocation.
param(
    [ValidateSet("desktop","small","native","demo","artwork","prior","performance","history","scale","replay")][string]$Group="desktop",
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Prefix='stage6-final',
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Target='Aether-v060',
    [string]$Python='python',
    [ValidateRange(1,999)][int]$First=1
)
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Group -eq 'native' -and !$PSBoundParameters.ContainsKey('Prefix')){$Prefix='stage6-native'}
function Invoke-AetherReleaseCase([string]$Mode,[string]$Name=$Mode,[string]$Size="1600x900",[string[]]$Options=@()){
    $run="$Prefix-$Name"
    if($Group -ne 'native' -and $Size -ne '1000x660' -and $Mode -notin @('stress','artperf','perf','profile') -and $Options -notcontains '-FixedCanvas'){$Options+='-RenderSize'}
    $log=Join-Path $Root ".cache\$run.txt"
    if(Test-Path -LiteralPath (Join-Path $Output "evidence\$run")){throw "A previous test exists for $run. Choose a new prefix."}
    & pwsh -NoProfile -NonInteractive -File (Join-Path $PSScriptRoot 'Verify.ps1') -Target $Target -Name $run -Mode $Mode -Size $Size @Options 2>&1 | Out-File -FilePath $log -Encoding utf8
    if($LASTEXITCODE){
        Get-Content -LiteralPath $log -Tail 18
        throw "$run failed. Inspect $log"
    }
    $result=Get-Content -LiteralPath (Join-Path $Output "evidence\$run\result.json") -Raw -Encoding utf8|ConvertFrom-Json
    if(!$result.passed -or !$result.inputIsolated -or !$result.unfocusable){throw "Release verification failed in $run"}
    Write-Output "$run   $($result.viewport)   $($result.checks.Count) checks"
}
switch($Group){
    'desktop' {
        foreach($mode in @('playback','workspace','observer','restore6')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'restore6' 'cursor-reopen' '1440x900' @('-Source',"$Prefix-playback")
        Invoke-AetherReleaseCase 'export' 'output' '1440x880'
        foreach($mode in @('scale','art','sharing','restore5')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'restore5' 'solution-reopen' '1440x900' @('-Source',"$Prefix-sharing")
        foreach($mode in @('laws','lawlesson','restore4')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'restore4' 'lesson-reopen' '1440x900' @('-Source',"$Prefix-lawlesson")
        foreach($mode in @('classroom','guide','history','restore3')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'restore3' 'reopen' '1440x900' @('-Source',"$Prefix-history")
        foreach($mode in @('builder','flow','compatibility','interval','physics','lab','compare')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'screens' 'screens' '1000x660'
        Invoke-AetherReleaseCase 'particles'
    }
    'native' {
        foreach($mode in @('playback','workspace','observer','restore6')){Invoke-AetherReleaseCase $mode}
        Invoke-AetherReleaseCase 'restore6' 'saved' '1600x900' @('-Source',"$Prefix-playback")
        Invoke-AetherReleaseCase 'guide'
    }
    'small' {
        foreach($mode in @('playback','workspace','observer','restore6','scale','art','sharing','classroom','laws','lawlesson','guide','history','builder','interval')){
            Invoke-AetherReleaseCase $mode "$mode-small" '1000x660'
        }
    }
    'demo' {
        Invoke-AetherReleaseCase 'artclip' 'artclip' '1920x1080' @('-FixedCanvas')
        Invoke-AetherReleaseCase 'orbitloop' 'orbitloop' '1440x900' @('-Scene','orbits','-Duration','24')
        Invoke-AetherReleaseCase 'export' 'export' '1440x880'
    }
    'artwork' {
        foreach($aspect in @('large','portrait','panorama')){
            Invoke-AetherReleaseCase 'plates' $aspect '1440x900' @('-Scene',$aspect)
        }
    }
    'prior' {
        Invoke-AetherReleaseCase 'lawclip' 'lawclip' '1920x1080' @('-FixedCanvas')
        Invoke-AetherReleaseCase 'labclip' 'labclip' '1600x900'
        Invoke-AetherReleaseCase 'encounterclip' 'encounterclip' '1920x1080' @('-FixedCanvas')
    }
    'performance' {
        foreach($n in $First..($First+2)){
            Invoke-AetherReleaseCase 'perf' "perf-$n" '2560x1440' @('-Duration','60')
        }
    }
    'history' {
        $name=if($First -eq 1){'profile'}else{"profile-$First"}
        Invoke-AetherReleaseCase 'profile' $name '2560x1440' @('-Duration','35')
    }
    'scale' {
        Invoke-AetherReleaseCase 'stress' "stress-$First" '2560x1440' @('-Duration','30')
        Invoke-AetherReleaseCase 'artperf' "artperf-$First" '2560x1440' @('-Duration','18')
    }
    'replay' {
        $case=Join-Path $Output "evidence\$Prefix-playback"
        $examples=Join-Path $Root "dist\$Target\Examples"
        & $Python -I -B (Join-Path $Root 'bench\playback_audit.py') $examples (Join-Path $case 'cursor.aether') --report (Join-Path $case 'independent.json') --chart (Join-Path $case 'chart.json')
        if($LASTEXITCODE){throw "Independent playhead and observer replay failed"}
        $folder=Join-Path $Output "evidence\$Prefix-sharing"
        & $Python -I -B (Join-Path $Root 'bench\solution_audit.py') (Join-Path $folder 'accepted.aether') --question (Join-Path $folder 'question.aether') --negative --report (Join-Path $folder 'independent.json')
        if($LASTEXITCODE){throw "Independent challenge replay failed"}
        $replays=@('interval')
        if(Test-Path -LiteralPath (Join-Path $Output "evidence\$Prefix-labclip\result.json")){$replays+='labclip'}
        foreach($mode in $replays){
            $folder=Join-Path $Output "evidence\$Prefix-$mode"
            $source=@(Get-ChildItem -LiteralPath (Join-Path $folder 'data\Exports') -Directory)
            if($source.Count -ne 1){throw "Expected one complete $mode export"}
            & $Python -I -B (Join-Path $Root 'bench\replay.py') $source[0].FullName --report (Join-Path $folder 'independent.json')
            if($LASTEXITCODE){throw "Independent replay failed for $mode"}
        }
        $folder=Join-Path $Output "evidence\$Prefix-history"
        & $Python -I -B (Join-Path $Root 'bench\collision_audit.py') (Join-Path $folder 'accepted.aether') --negative --report (Join-Path $folder 'independent.json')
        if($LASTEXITCODE){throw "Independent history check failed"}
    }
}
