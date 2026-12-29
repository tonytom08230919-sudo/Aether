param([string]$Name='',[string]$Target='')
. (Join-Path $PSScriptRoot 'Env.ps1')
if(!$Name){$Name='continuation-'+(Get-Date -Format 'yyyyMMdd-HHmmss')}
if($Name -notmatch '^[a-zA-Z0-9_-]+$' -or $Target -notmatch '^[a-zA-Z0-9_-]*$'){throw 'Unexpected label.'}
$dest=Join-Path $Output "evidence\$Name"
if(Test-Path -LiteralPath $dest){throw "Evidence exists. Choose a new label. $dest"}
[IO.Directory]::CreateDirectory($dest)|Out-Null
if($Target){
    $working=Join-Path $Root "dist\$Target"
    $fixture=Join-Path $working 'Portability'
    $exe=Join-Path $working 'Aether.exe'
    $log=Join-Path $dest 'godot.log'
    Remove-Item Env:DOTNET_ROOT,Env:DOTNET_ROOT_X64 -ErrorAction SilentlyContinue
    $env:PATH=($env:PATH.Split(';')|Where-Object {$_ -ne (Split-Path $Dotnet)}) -join ';'
    $options=@('--headless','--disable-crash-handler','--log-file',('"{0}"' -f $log),'--','--verify=portability',('--fixture="{0}"' -f $fixture),('--out="{0}"' -f $dest))
    $encounter=Join-Path $working 'Examples\相遇与合并 · 双时间线.aether'
    $options+=('--encounter="{0}"' -f $encounter)
    $lawSample=Join-Path $working 'Examples\定律对照 · 四组同初态.aether'
    $options+=('--laws="{0}"' -f $lawSample)
    $options+=('--examples5="{0}"' -f (Join-Path $working 'Examples'))
    $options+=('--examples6="{0}"' -f (Join-Path $working 'Examples'))
    $job=Start-Process -FilePath $exe -ArgumentList $options -WorkingDirectory $working -PassThru -WindowStyle Hidden -RedirectStandardError "$log.err" -RedirectStandardOutput "$log.stdout"
    if(!$job.WaitForExit(60000)){if(!$job.HasExited){$job.Kill()};throw 'Portability test timed out.'}
    Get-Content -LiteralPath $log -Tail 10
    if($job.ExitCode -ne 0 -or (Select-String -LiteralPath $log,"$log.err","$log.stdout" -Pattern '^ERROR:|^WARNING:|CHECK FAILED|Unhandled exception' -Quiet)){throw "Inspect $log"}
    $fork=Get-Content -LiteralPath (Join-Path $dest 'encounter.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $law=Get-Content -LiteralPath (Join-Path $dest 'laws.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $studio=Get-Content -LiteralPath (Join-Path $dest 'studio.json') -Raw -Encoding utf8 | ConvertFrom-Json
    $playback=Get-Content -LiteralPath (Join-Path $dest 'playback.json') -Raw -Encoding utf8 | ConvertFrom-Json
    if(!$playback.passed -or $playback.rows.Count -ne 2){throw 'Failed to reproduce the stage 6 examples.'}
    if(!$studio.passed -or $studio.rows.Count -ne 4){throw 'Failed to reproduce the stage 5 examples.'}
    if(!$law.passed -or $law.comparisons.Count -ne 8){throw 'Failed to reproduce the four law examples.'}
    if(!$fork.passed -or $fork.comparisons.Count -ne 5){throw 'Failed to reproduce both branches.'}
}else{
    Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
    $checks=Join-Path $Root 'checks\bin\Release\net10.0\Aether.Checks.dll'
    & $Dotnet $checks --prepare-portability $dest
    if($LASTEXITCODE){throw 'Failed to generate continuation and negative cases.'}
    & $Dotnet $checks --verify-portability $dest $dest
    if($LASTEXITCODE){throw 'Independent process could not reproduce the reference.'}
}
$result=Get-Content -LiteralPath (Join-Path $dest 'result.json') -Raw -Encoding utf8 | ConvertFrom-Json
if(!$result.passed -or $result.observations.Count -ne 20){throw "Invalid portability report $dest"}
Write-Output "PASS $($result.origin) -> $($result.platform) / $dest"
