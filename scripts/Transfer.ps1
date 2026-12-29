#requires -Version 7.4
# Three local processes. This exercises different runtime settings, not a second physical device.
param([string]$Name='stage6-final-transfer',[string]$Prefix='stage6-final',[string]$Target='Aether-v060',[string]$Python='python')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Name -notmatch '^stage6-[a-z0-9-]+$' -or $Prefix -notmatch '^stage6-[a-z0-9-]+$' -or $Target -notmatch '^Aether-v060[a-zA-Z0-9_-]*$'){
    throw 'Unexpected verification name.'
}
$evidence=Join-Path $Output 'evidence'
$dest=Join-Path $evidence $Name
if(Test-Path -LiteralPath $dest){throw 'Use a fresh evidence label.'}
$package=Join-Path $Root "dist\$Target"
$published=Join-Path $evidence "$Prefix-published"
$shared=Join-Path $evidence "$Prefix-sharing"
$core=Join-Path $package 'data_Aether_windows_x86_64\Aether.Physics.dll'
$expected=(Get-Content -LiteralPath "$published\result.json" -Raw | ConvertFrom-Json).assembly
if((Get-FileHash -LiteralPath $core).Hash -ne $expected){throw 'Different release DLL.'}
$cases=[ordered]@{
    bloom=Join-Path $package 'Examples\日冕花 · 进动长曝光.aether'
    cluster=Join-Path $package 'Examples\自引力星团 · 2048 颗.aether'
    shared=Join-Path $shared 'accepted.aether'
    belt=Join-Path $published 'scale\belt.aether'
}
Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
$runner=Join-Path $dest 'runner'
$control=Join-Path $dest 'control'
foreach($dir in @($runner,$control)){[IO.Directory]::CreateDirectory($dir)|Out-Null}
foreach($file in @('Aether.Checks.dll','Aether.Checks.deps.json','Aether.Checks.runtimeconfig.json')){
    Copy-Item -LiteralPath (Join-Path $Root "checks\bin\Release\net10.0\$file") -Destination $runner
}
Copy-Item -LiteralPath $core -Destination $runner
foreach($entry in $cases.GetEnumerator()){
    Copy-Item -LiteralPath $entry.Value -Destination (Join-Path $control ($entry.Key+'.aether'))
}
$start=Join-Path $dest '发件 原版'
$reply=Join-Path $dest '返回 修改版'
$given=$env:DOTNET_EnableHWIntrinsic
$cores=$env:DOTNET_PROCESSOR_COUNT
try{
    foreach($role in @('send','receive','return')){
        $env:DOTNET_PROCESSOR_COUNT=if($role -eq 'receive'){'1'}else{'4'}
        $env:DOTNET_EnableHWIntrinsic=if($role -eq 'receive'){'0'}else{'1'}
        $from,$to=switch($role){
            'send'    {$control;$start}
            'receive' {$start;$reply}
            'return'  {$reply;$dest}
        }
        & $Dotnet (Join-Path $runner 'Aether.Checks.dll') --transfer $role $from $to
        if($LASTEXITCODE){throw "Transfer failed at $role"}
        $record=Get-Content -LiteralPath "$to\transfer.json" -Raw -Encoding utf8|ConvertFrom-Json
        if(!$record.passed -or $record.role -ne $role -or $record.assembly -ne $expected -or $record.rows.Count -ne 4){
            throw "Wrong transfer result for $role"
        }
        foreach($row in $record.rows){
            if((Get-FileHash -LiteralPath "$from\$($row.id).aether").Hash -ne $row.input){throw 'Changed input'}
        }
        Copy-Item -LiteralPath "$to\transfer.json" -Destination "$dest\$role.json"
    }
}finally{
    $env:DOTNET_PROCESSOR_COUNT=$cores
    $env:DOTNET_EnableHWIntrinsic=$given
}
foreach($kind in @('question','solution')){
    Copy-Item -LiteralPath "$reply\narrow-$kind.aether" -Destination $dest
}
Write-Output "PASS 4 -> 1 -> 4, edited target at step $($record.revised.hit)"
& $Python -I -B (Join-Path $Root 'bench\transfer_audit.py') $dest --report (Join-Path $dest 'result.json')
if($LASTEXITCODE){throw 'Independent return audit failed.'}
