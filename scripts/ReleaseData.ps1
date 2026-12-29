# Release payload shared by Windows and the macOS test archive.
function Copy-AetherReleaseData([string] $Destination,[string] $ChecksName,[string] $FixtureName) {
    if($ChecksName -notmatch '^[a-zA-Z0-9_-]*$' -or $FixtureName -notmatch '^[a-zA-Z0-9_-]*$'){throw 'Invalid evidence name'}
    $checks=if($ChecksName){Join-Path $Output "evidence\$ChecksName\artifacts"}else{$Output}
    $exampleDir=Join-Path $Destination 'Examples'
    [IO.Directory]::CreateDirectory($exampleDir)|Out-Null
    $sample=Join-Path $checks 'evidence\四宇宙 · 百周期.aether'
    if($ChecksName -and !(Test-Path -LiteralPath $sample)){throw "Missing sample from $ChecksName"}
    if(Test-Path -LiteralPath $sample){Copy-Item -LiteralPath $sample -Destination $exampleDir -Force}
    $study=Join-Path $checks 'check-files\study.aether'
    if(Test-Path -LiteralPath $study){Copy-Item -LiteralPath $study -Destination (Join-Path $exampleDir '区间复算 · 三段.aether') -Force}
    $encounter=Join-Path $checks 'evidence\相遇与合并 · 双时间线.aether'
    if($ChecksName){
        $audit=Get-Content -LiteralPath (Join-Path $checks 'evidence\collision-review.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if(!$audit.passed -or $audit.merge.step -ne 647 -or $audit.lines.Count -ne 2){throw 'Missing collision verification.'}
        if(!(Test-Path -LiteralPath $study) -or !(Test-Path -LiteralPath $encounter)){throw 'Missing stage 3 examples.'}
    }
    $handbook=Join-Path $checks 'evidence\实验手册.html'
    if($ChecksName){
        $studio=Get-Content -LiteralPath (Join-Path $checks 'evidence\studio.json') -Raw -Encoding utf8 | ConvertFrom-Json
        $solution=Get-Content -LiteralPath (Join-Path $checks 'evidence\solution-review.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if(!$studio.passed -or $studio.rows.Count -ne 4 -or !$solution.passed -or !$solution.blankVerified -or
            $solution.negative.Count -ne 8 -or $solution.attempts.Count -ne 2 -or $solution.attempts[1].stop -ne 2217){throw 'Incomplete stage 5 verification.'}
        foreach($file in @('穿过光环 · 两次尝试.aether','穿过光环 · 空白题目.aether','自引力星团 · 2048 颗.aether','日冕花 · 进动长曝光.aether')){
            $case=Join-Path $checks "evidence\$file"
            $hash=(Get-FileHash -LiteralPath $case).Hash
            if($hash -ne ($studio.rows | Where-Object file -eq $file).digest){throw "Stale evidence for $file"}
            if($file -like '*两次尝试*' -and $hash -ne $solution.sha256){throw 'Stale solution replay.'}
            Copy-Item -LiteralPath $case -Destination $exampleDir -Force
        }
    }
    if($ChecksName){
        $playback=Get-Content -LiteralPath (Join-Path $checks 'evidence\playback.json') -Raw -Encoding utf8 | ConvertFrom-Json
        $pair=Get-Content -LiteralPath (Join-Path $checks 'evidence\pair-replay.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if(!$playback.passed -or $playback.rows.Count -ne 2 -or !$pair.passed -or $pair.segments -ne 2 -or $pair.observations -ne 735 -or $pair.half_step_checks -ne 2){
            throw 'Missing timeline and pair replay results.'
        }
        foreach($file in @('时间轴 · 合并前回放.aether','天体观测 · 任意配对.aether')){
            $case=Join-Path $checks "evidence\$file"
            $row=$playback.rows | Where-Object file -eq $file
            if(!$row.ok -or $row.branches -ne 0 -or (Get-FileHash -LiteralPath $case).Hash -ne $row.digest){throw "Stale evidence for $file"}
            Copy-Item -LiteralPath $case -Destination $exampleDir -Force
        }
        $manualInfo=Get-Content -LiteralPath (Join-Path $checks 'evidence\handbook.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if($manualInfo.terms -ne 106){throw 'Incomplete new guide.'}
        if($manualInfo.runs -ne 84 -or $manualInfo.cards -ne 14 -or $manualInfo.definitions -ne 42 -or $manualInfo.terms -lt 70 -or (Get-FileHash -LiteralPath $handbook).Hash -ne $manualInfo.sha256){throw 'Incomplete experiment handbook.'}
    }
    if(Test-Path -LiteralPath $handbook){Copy-Item -LiteralPath $handbook -Destination $Destination -Force}
    $laws=Join-Path $checks 'evidence\定律对照 · 四组同初态.aether'
    if($ChecksName){
        $studyReport=Get-Content -LiteralPath (Join-Path $checks 'evidence\lab-reference.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if(!$studyReport.passed -or $studyReport.runs.Count -ne 84 -or !(Test-Path -LiteralPath $laws)){throw 'Missing classroom verification.'}
        foreach($set in @('law','mixed')){
            $independent=Get-Content -LiteralPath (Join-Path $checks "evidence\$set-replay.json") -Raw -Encoding utf8 | ConvertFrom-Json
            if(!$independent.passed -or $independent.work_rows -le 0 -or $independent.half_step_checks -ne 4){throw "Missing $set verification."}
        }
    }
    if(Test-Path -LiteralPath $laws){Copy-Item -LiteralPath $laws -Destination $exampleDir -Force}
    if(Test-Path -LiteralPath $encounter){Copy-Item -LiteralPath $encounter -Destination $exampleDir -Force}
    Copy-Item -LiteralPath (Join-Path $Root 'bench\collision_audit.py') -Destination $Destination -Force
    Copy-Item -LiteralPath (Join-Path $Root 'bench\solution_audit.py') -Destination $Destination -Force
    Copy-Item -LiteralPath (Join-Path $Root 'docs\快速开始.txt'),(Join-Path $Root 'bench\replay.py') -Destination $Destination -Force
    if($FixtureName){
        $port=Join-Path $Destination 'Portability'
        [IO.Directory]::CreateDirectory($port)|Out-Null
        $src=Join-Path $Output "evidence\$FixtureName"
        $report=Get-Content -LiteralPath (Join-Path $src 'result.json') -Raw -Encoding utf8 | ConvertFrom-Json
        if(!$report.passed){throw 'No valid reference report'}
        foreach($file in @('continuation.aether','reference.json')){
            Copy-Item -LiteralPath (Join-Path $src $file) -Destination $port -Force
        }
    }
}
