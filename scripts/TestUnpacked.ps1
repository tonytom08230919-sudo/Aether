#requires -Version 7.4
# Run only on your own local release. The tests launch the extracted app and,
# with -Rebuild, compile and run the code in the matching source archive.
param([string]$Name='stage6-unpacked',[switch]$IncludePrior,[switch]$Rebuild)
$ErrorActionPreference='Stop'
$base=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if($Name -notmatch '^stage6-[a-zA-Z0-9_-]+$'){throw 'Use a fresh stage 6 label.'}
$work=Join-Path $base ".cache\verify060-$Name"
$reports=Join-Path $base "artifacts\evidence\$Name"
if((Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath $reports)){throw 'Choose a new verification name.'}
[IO.Directory]::CreateDirectory($reports)|Out-Null
$env:TEMP=Join-Path $work 'tmp'
[IO.Directory]::CreateDirectory($env:TEMP)|Out-Null
$env:TMP=$env:TEMP
$env:DOTNET_ROOT=$null
$env:DOTNET_ROOT_X64=$null
$env:PATH=($env:PATH.Split(';')|Where-Object {$_ -ne (Join-Path $base '.tools\dotnet')}) -join ';'
function Expand-AetherVerifiedArchive([string]$Suffix,[string]$OutputDir){
    $zip=Join-Path $base "dist\Aether-v060-Windows-x64$Suffix.zip"
    $expected=(Get-Content -LiteralPath "$zip.sha256" -Encoding utf8 -Raw).Trim()
    $digest=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if($expected -ne ($digest+'  '+[IO.Path]::GetFileName($zip))){throw "Archive digest differs: $zip"}
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$OutputDir)
    return $digest
}
$buildHash=Expand-AetherVerifiedArchive '' (Join-Path $work '运行 包')
$here=Join-Path $work '运行 包\Aether'
$examples=Join-Path $here 'Examples'
$checks=[ordered]@{}
function Invoke-AetherArchiveTest([string]$Mode,[string]$Label,[string]$Size,[string[]]$Extra=@(),[string]$NativeViewport=''){
    if($Label -notmatch '^[a-z0-9-]+$' -or $Size -notmatch '^\d{3,4}x\d{3,4}$'){throw 'Invalid archive test name or size.'}
    $out=Join-Path $reports $Label
    $working=$here
    $fixed=$NativeViewport -ne ''
    if($fixed){
        # A small desktop can clip even a hidden, borderless Windows client.
        # Re-extract the identical files and change only this private render canvas.
        $copy=Join-Path $work '定幅 复测'
        $working=Join-Path $copy 'Aether'
        if(!(Test-Path -LiteralPath $working)){
            $secondHash=Expand-AetherVerifiedArchive '' $copy
            if($secondHash -ne $buildHash){throw 'Windows ZIP changed between tests.'}
        }
        $width,$height=$Size.Split('x')
        $canvas=@('config_version=5','[display]',"window/size/viewport_width=$width","window/size/viewport_height=$height",
                  'window/stretch/mode="viewport"','window/stretch/aspect="keep"')
        $canvas | Set-Content -LiteralPath (Join-Path $working 'override.cfg') -Encoding utf8NoBOM
    }
    [IO.Directory]::CreateDirectory($out)|Out-Null
    $opts=@('--windowed','--position','-24000,-24000','--disable-crash-handler','--audio-driver','Dummy','--resolution',$Size,
        '--max-fps','80','--log-file',('"{0}\godot.log"' -f $out),'--',"--verify=$Mode",
        ('--out="{0}"' -f $out),('--data="{0}\实验 记录"' -f $out))+$Extra
    $proc=Start-Process -FilePath (Join-Path $working 'Aether.exe') -WorkingDirectory $working -WindowStyle Hidden -ArgumentList $opts -PassThru -RedirectStandardError "$out\host.err" -RedirectStandardOutput "$out\host.stdout"
    if(!$proc.WaitForExit(180000)){
        if(!$proc.HasExited){$proc.Kill()}
        throw "Aether archive test timed out. $out"
    }
    if($proc.ExitCode -or (Select-String -LiteralPath "$out\godot.log","$out\host.err","$out\host.stdout" -Pattern '^ERROR:|^WARNING:|CHECK FAILED|Unhandled exception' -Quiet)){
        throw "Archive test failed. Inspect $out"
    }
    $result=Get-Content -LiteralPath "$out\result.json" -Raw -Encoding utf8|ConvertFrom-Json
    if(!$result.passed -or $result.run -ne $Mode -or !$result.checks.Count -or !$result.inputIsolated -or !$result.unfocusable){
        throw "Incomplete or non-isolated result in $out"
    }
    if($result.viewport -ne ('('+$Size.Replace('x',', ')+')')){
        if($fixed){throw "Actual viewport differs from $Size in $out after fixed canvas retry"}
        $original=Get-Item -LiteralPath $out
        if($original.Parent.FullName -ne $reports -or $original.Name -ne $Label -or
           ($original.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Test-Path -LiteralPath "$out-native")){
            throw 'Unexpected native evidence location.'
        }
        Rename-Item -LiteralPath $original.FullName -NewName "$Label-native"
        Write-Output "PASS native $Label at $($result.viewport), repeating at $Size on the private canvas"
        Invoke-AetherArchiveTest -Mode $Mode -Label $Label -Size $Size -Extra $Extra -NativeViewport $result.viewport
        return
    }
    if($fixed){
        $originalResult=Get-Content -LiteralPath "$out-native\result.json" -Raw -Encoding utf8|ConvertFrom-Json
        if($originalResult.checks.Count -ne $result.checks.Count){throw "Different check counts in $Label"}
        $canvas | Set-Content -LiteralPath "$out\canvas.cfg" -Encoding utf8NoBOM
    }else{$NativeViewport=$result.viewport}
    $checks[$Label]=[ordered]@{count=$result.checks.Count;viewport=$result.viewport;nativeViewport=$NativeViewport;fixedCanvas=$fixed}
    Write-Output "PASS unpacked $Label $($result.viewport)  $($result.checks.Count) checks"
}
Invoke-AetherArchiveTest 'workspace' 'workspace' '1000x660'
Invoke-AetherArchiveTest 'playback' 'playback' '1366x768'
Invoke-AetherArchiveTest 'restore6' 'cursor-reopen' '1280x720' @(('"{0}\playback\cursor.aether"' -f $reports))
Invoke-AetherArchiveTest 'restore6' 'restore6' '1366x768' @(('"{0}\时间轴 · 合并前回放.aether"' -f $examples))
Invoke-AetherArchiveTest 'observer' 'observer' '1366x768'
Invoke-AetherArchiveTest 'guide' 'guide' '1366x768'
Invoke-AetherArchiveTest 'art' 'art' '1366x768'
Invoke-AetherArchiveTest 'scale' 'scale' '1280x720'
Invoke-AetherArchiveTest 'sharing' 'sharing' '1000x660'
Invoke-AetherArchiveTest 'restore5' 'solution-reopen' '1280x720' @(('"{0}\sharing\accepted.aether"' -f $reports))
Invoke-AetherArchiveTest 'restore5' 'restore5' '1366x768' @(('"{0}\穿过光环 · 两次尝试.aether"' -f $examples))
Invoke-AetherArchiveTest 'builder' 'builder' '1280x720'
Invoke-AetherArchiveTest 'history' 'history' '1440x900'
Invoke-AetherArchiveTest 'restore3' 'reopen' '1000x660' @(('"{0}\history\accepted.aether"' -f $reports))
Invoke-AetherArchiveTest 'restore3' 'restore3' '1366x768' @(('"{0}\相遇与合并 · 双时间线.aether"' -f $examples))
Invoke-AetherArchiveTest 'laws' 'laws' '1000x660'
Invoke-AetherArchiveTest 'classroom' 'classroom' '1366x768'
Invoke-AetherArchiveTest 'lawlesson' 'lawlesson' '1280x720'
Invoke-AetherArchiveTest 'restore4' 'lesson-reopen' '1000x660' @(('"{0}\lawlesson\accepted.aether"' -f $reports))
Invoke-AetherArchiveTest 'restore4' 'restore4' '1366x768' @(('"{0}\定律对照 · 四组同初态.aether"' -f $examples))
if($IncludePrior){
    Invoke-AetherArchiveTest 'compatibility' 'compatibility' '1440x900' @(
        ('--legacy="{0}\checks\fixtures\四宇宙 · 百周期.aether"' -f $base),
        ('--legacy2="{0}\checks\fixtures\区间复算 · 三段.aether"' -f $base),
        ('--legacy3="{0}\checks\fixtures\相遇与合并 · 双时间线.aether"' -f $base),
        ('--legacy4="{0}\checks\fixtures\定律对照 · 四组同初态.aether"' -f $base),
        ('--legacy5="{0}\checks\fixtures\穿过光环 · 两次尝试.aether"' -f $base)
    )
}
$record=[ordered]@{binary=$buildHash;ui=$checks;rebuilt=$false}
$record | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$reports\windows.json" -Encoding utf8NoBOM
if($Rebuild){
    $record.source=Expand-AetherVerifiedArchive '-source' (Join-Path $work '源码 复核')
    $source=Join-Path $work '源码 复核\Aether'
    $private=Join-Path $source '.cache\downloads'
    [IO.Directory]::CreateDirectory($private)|Out-Null
    foreach($file in @('godot.zip','sdk.zip','templates.zip')){
        Copy-Item -LiteralPath (Join-Path $base ".cache\downloads\$file") -Destination $private
    }
    Push-Location $source
    try{
        function Invoke-AetherSourceCommand([string]$ScriptName,[string[]]$Options=@()){
            $file=Join-Path $source "scripts\$ScriptName.ps1"
            $log=Join-Path $reports "$ScriptName.log"
            & pwsh -NoProfile -NonInteractive -File $file @Options 2>&1 | Out-File -FilePath $log -Encoding utf8
            Get-Content -LiteralPath $log -Tail 6
            if($LASTEXITCODE){throw "Source verification failed. Inspect $log"}
        }
        Invoke-AetherSourceCommand 'Setup' @('-Offline')
        Invoke-AetherSourceCommand 'Build'
        Invoke-AetherSourceCommand 'Check' @('-Name','rebuilt')
        $ev=Join-Path $source 'artifacts\evidence\rebuilt\artifacts\evidence'
        Copy-Item -LiteralPath "$ev\tests.json","$ev\impact-sweep.json","$ev\studio.json","$ev\playback.json" -Destination $reports
        $studio=Get-Content -LiteralPath "$reports\studio.json" -Raw | ConvertFrom-Json
        if(!$studio.passed -or $studio.rows.Count -ne 4){throw 'Rebuilt stage 5 examples failed'}
        $playback=Get-Content -LiteralPath "$reports\playback.json" -Raw | ConvertFrom-Json
        if(!$playback.passed -or $playback.rows.Count -ne 2){throw 'Rebuilt stage 6 examples failed'}
        foreach($row in ($studio.rows+$playback.rows)){
            if((Get-FileHash -LiteralPath (Join-Path $examples $row.file)).Hash -ne $row.digest){throw "Example mismatch after rebuild: $($row.file)"}
        }
        $testResult=Get-Content -LiteralPath "$reports\tests.json" -Encoding utf8 -Raw|ConvertFrom-Json
        if($testResult.failed -or $testResult.passed -lt 150){throw 'Incomplete core test run'}
        $record.core=$testResult.passed
        $record.rebuilt=$true
    }finally{Pop-Location}
}
$record.passed=$true
$record|ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$reports\result.json" -Encoding utf8NoBOM
Write-Output "Unpacked release verified. Evidence at $reports"
