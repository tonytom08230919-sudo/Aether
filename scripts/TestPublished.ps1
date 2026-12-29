#requires -Version 7.4
param([string]$Target='Aether-v060',[string]$Name='stage6-final-published',[string]$Python='python')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Target -notmatch '^Aether-v060[a-zA-Z0-9_-]*$' -or $Name -notmatch '^stage6-[a-zA-Z0-9_-]+$'){
    throw 'Use a stage 6 build and a simple verification name.'
}
$work=Join-Path $Output "evidence\$Name"
if(Test-Path -LiteralPath $work){throw "Use a fresh evidence name. $work"}
$release=Join-Path $Root "dist\$Target"
$library=Join-Path $release 'data_Aether_windows_x86_64\Aether.Physics.dll'
if(!(Test-Path -LiteralPath $library)){throw "Missing Windows build: $library"}
$runner=Join-Path $work 'runner'
[IO.Directory]::CreateDirectory($runner)|Out-Null
# Check the actual ExportRelease binary, using the same test driver in isolation.
Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
foreach($file in @('Aether.Checks.dll','Aether.Checks.deps.json','Aether.Checks.runtimeconfig.json')){
    Copy-Item -LiteralPath (Join-Path $Root "checks\bin\Release\net10.0\$file") -Destination $runner
}
Copy-Item -LiteralPath $library -Destination $runner
Push-Location $work
try{
    & $Dotnet (Join-Path $runner 'Aether.Checks.dll') --test
    if($LASTEXITCODE){throw 'Published tests failed.'}
    $tests=Get-Content -Raw -Encoding utf8 'artifacts/evidence/tests.json' | ConvertFrom-Json
    $sweep=Get-Content -Raw -Encoding utf8 'artifacts/evidence/impact-sweep.json' | ConvertFrom-Json
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $library).Hash.ToLowerInvariant()
    if($tests.failed -or $tests.passed -lt 150 -or !$sweep.passed -or $sweep.digest -ne $hash -or $sweep.count -ne 1024){
        throw 'Published physics library or contact sweep mismatch.'
    }
    $matchesFound=@{}
    foreach($entry in @(
        @('时间轴 · 合并前回放.aether','evidence/时间轴 · 合并前回放.aether'),
        @('天体观测 · 任意配对.aether','evidence/天体观测 · 任意配对.aether'),
        @('穿过光环 · 空白题目.aether','evidence/穿过光环 · 空白题目.aether'),
        @('穿过光环 · 两次尝试.aether','evidence/穿过光环 · 两次尝试.aether'),
        @('日冕花 · 进动长曝光.aether','evidence/日冕花 · 进动长曝光.aether'),
        @('自引力星团 · 2048 颗.aether','evidence/自引力星团 · 2048 颗.aether'),
        @('定律对照 · 四组同初态.aether','evidence/定律对照 · 四组同初态.aether'),
        @('相遇与合并 · 双时间线.aether','evidence/相遇与合并 · 双时间线.aether'),
        @('区间复算 · 三段.aether','check-files/study.aether'),
        @('四宇宙 · 百周期.aether','evidence/四宇宙 · 百周期.aether')
    )){
        $expected=Join-Path $release ('Examples/'+$entry[0])
        $file=Join-Path $work ('artifacts/'+$entry[1])
        $actual=(Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant()
        if($actual -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $expected).Hash){throw "Regenerated example differs: $file"}
        $matchesFound[$entry[0]]=$actual
    }
    $scale=Join-Path $work 'scale'
    & $Dotnet (Join-Path $runner 'Aether.Checks.dll') --scale $scale
    if($LASTEXITCODE){throw 'Failed to generate force and position evidence.'}
    & $Python -B (Join-Path $Root 'bench\scale_audit.py') $scale (Join-Path $scale 'validated.json')
    if($LASTEXITCODE -or (Get-FileHash -LiteralPath (Join-Path $runner 'Aether.Physics.dll')).Hash -ne $hash){throw 'Scale verification failed.'}
    [ordered]@{passed=$true;assembly=$hash;checks=$tests.passed;impacts=$sweep.count;matched=$matchesFound;scale=$true} |
        ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $work 'result.json') -Encoding utf8NoBOM
    Write-Output "Published core verified. Evidence at $work"
}finally{Pop-Location}
