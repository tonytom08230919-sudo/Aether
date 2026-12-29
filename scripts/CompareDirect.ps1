#requires -Version 7.4
# Optional A/B test against the archived 0.5 preview. Neither library is modified.
param([string]$Name='stage5-final-change',[string]$Source='stage5-final-direct',[string]$Python='python',
      [string]$Previous='')
. (Join-Path $PSScriptRoot 'Env.ps1')
if ($Name -notmatch '^stage5-[a-zA-Z0-9_-]+$' -or $Source -notmatch '^stage5-[a-zA-Z0-9_-]+$') { throw 'Use an evidence label.' }
if (!$Previous) { $Previous=Join-Path $Root '.cache\baseline050\dist\Aether-v050\data_Aether_windows_x86_64\Aether.Physics.dll' }
$before='4e0d65e5eda80a1abf2de0d919b255eda234aea18c555de81f0a7567b5d8892b'
$src=Join-Path $Output "evidence\$Source"
$dest=Join-Path $Output "evidence\$Name"
$release=Get-Content -LiteralPath "$src\result.json" -Raw | ConvertFrom-Json
$after="$src\runner\Aether.Physics.dll"
if ((Get-FileHash -LiteralPath $Previous).Hash -ne $before -or !$release.passed -or
    (Get-FileHash -LiteralPath $after).Hash -ne $release.assembly) { throw 'Use the original preview and verified release DLLs.' }
if (Test-Path -LiteralPath $dest) { throw 'Use a fresh folder.' }
foreach ($tag in @('old','new')) {
    $runner=Join-Path $dest $tag
    [IO.Directory]::CreateDirectory($runner) | Out-Null
    foreach ($file in @('Aether.Checks.dll','Aether.Checks.deps.json','Aether.Checks.runtimeconfig.json')) {
        Copy-Item -LiteralPath "$src\runner\$file" -Destination $runner
    }
    $lib=if ($tag -eq 'old') { $Previous } else { $after }
    Copy-Item -LiteralPath $lib -Destination "$runner\Aether.Physics.dll"
}
$harness=(Get-FileHash -LiteralPath "$src\runner\Aether.Checks.dll").Hash.ToLowerInvariant()
$order=@('old1','new1','new2','old2','old3','new3')
foreach ($profile in $order) {
    $runner=Join-Path $dest $profile.Substring(0,3)
    $checks=Join-Path $runner 'Aether.Checks.dll'
    if ((Get-FileHash -LiteralPath $checks).Hash -ne $harness) { throw 'Harness differs.' }
    & $Dotnet $checks --direct $dest $profile
    if ($LASTEXITCODE) { throw "Failed on $profile" }
}
[ordered]@{order=$order;harness=$harness;previous=$before;current=$release.assembly} | ConvertTo-Json |
    Set-Content -Encoding utf8NoBOM -LiteralPath "$dest\run.json"
& $Python -I -B -X utf8 (Join-Path $Root 'bench\direct_change.py') $dest $src --report "$dest\result.json"
if ($LASTEXITCODE) { throw 'Direct solver comparison failed.' }
