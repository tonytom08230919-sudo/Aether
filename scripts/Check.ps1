param([switch]$Reference,[string]$Python='python',[string]$Name='')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Name -and $Name -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Invalid check label.'}
$work=if($Name){Join-Path $Output "evidence\$Name"}else{$Root}
[IO.Directory]::CreateDirectory($work)|Out-Null
Push-Location $work
try{
    Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
    $options=@('--test')
    if($Reference){$options+='--bench'}
    & $Dotnet (Join-Path $Root 'checks\bin\Release\net10.0\Aether.Checks.dll') @options
    if($LASTEXITCODE){throw "Aether checks failed ($LASTEXITCODE)"}
    if($Reference){
        & $Python -I -B (Join-Path $Root 'bench\solution_audit.py') 'artifacts/evidence/穿过光环 · 两次尝试.aether' --question 'artifacts/evidence/穿过光环 · 空白题目.aether' --negative --report 'artifacts/evidence/solution-review.json'
        if($LASTEXITCODE){throw "Independent challenge review failed ($LASTEXITCODE)"}
        & $Python -I -B (Join-Path $Root 'bench\collision_audit.py') 'artifacts/evidence/相遇与合并 · 双时间线.aether' --negative --tracks --report 'artifacts/evidence/collision-review.json'
        if($LASTEXITCODE){throw "Independent collision review failed ($LASTEXITCODE)"}
        & $Python -B (Join-Path $Root 'bench\encounter_reference.py')
        if($LASTEXITCODE){throw "Independent continuous encounter check failed ($LASTEXITCODE)"}
        $study=Get-Content 'artifacts/evidence/interval-path.txt' -Raw
        & $Python -B (Join-Path $Root 'bench\replay.py') $study --report 'artifacts/evidence/interval-review.json'
        if($LASTEXITCODE){throw "Independent interval replay failed ($LASTEXITCODE)"}
        foreach($series in @('law','mixed','pair')){
            & $Python -I -B (Join-Path $Root 'bench\replay.py') "artifacts/evidence/$series-interval" --report "artifacts/evidence/$series-replay.json"
            if($LASTEXITCODE){throw "Independent $series review failed ($LASTEXITCODE)"}
        }
        & $Python -B (Join-Path $Root 'bench\laboratory_reference.py')
        if($LASTEXITCODE){throw "Classroom DOP853 verification failed ($LASTEXITCODE)"}
        & $Python -I -B (Join-Path $Root 'scripts\Study4.py') 'artifacts/evidence'
        if($LASTEXITCODE){throw "Classroom handbook generation failed ($LASTEXITCODE)"}
        & $Python -B (Join-Path $Root 'bench\test_replay.py') $study --mixed 'artifacts/evidence/mixed-interval' --report 'artifacts/evidence/interval-negative.json'
        if($LASTEXITCODE){throw "Invalid interval data was not detected ($LASTEXITCODE)"}
        & $Python -B (Join-Path $Root 'bench\reference.py')
        if($LASTEXITCODE){throw "DOP853 reference check failed ($LASTEXITCODE)"}
    }
}finally{Pop-Location}
