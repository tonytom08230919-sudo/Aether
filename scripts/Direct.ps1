#requires -Version 7.4
param([string]$Name='stage6-final-direct',[string]$Source='stage6-final-published',[string]$Python='python')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Name -notmatch '^stage6-[a-zA-Z0-9_-]+$' -or $Source -notmatch '^stage6-[a-zA-Z0-9_-]+$'){throw 'Use an evidence label.'}
$dest=Join-Path $Output "evidence\$Name"
$src=Join-Path $Output "evidence\$Source"
$report=Get-Content (Join-Path $src 'result.json') -Raw|ConvertFrom-Json
$core=Join-Path $src 'runner\Aether.Physics.dll'
if(!$report.passed -or (Get-FileHash $core).Hash -ne $report.assembly){throw 'Use a verified published library.'}
if(Test-Path -LiteralPath $dest){throw 'Use a new evidence folder.'}
Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
$runner=Join-Path $dest 'runner'
[IO.Directory]::CreateDirectory($runner)|Out-Null
foreach($file in @('Aether.Checks.dll','Aether.Checks.deps.json','Aether.Checks.runtimeconfig.json')){
    Copy-Item -LiteralPath (Join-Path $Root "checks\bin\Release\net10.0\$file") -Destination $runner
}
Copy-Item -LiteralPath $core -Destination $runner
$keys=@('DOTNET_PROCESSOR_COUNT','DOTNET_EnableAVX512','DOTNET_EnableAVX','DOTNET_EnableHWIntrinsic')
$previous=@{}
foreach($key in $keys){$previous[$key]=[Environment]::GetEnvironmentVariable($key)}
try{
    foreach($profile in @('native','single','compact','narrow','scalar')){
        $env:DOTNET_PROCESSOR_COUNT=if($profile -eq 'single'){'1'}else{'4'}
        $env:DOTNET_EnableAVX512=if($profile -in @('compact','narrow')){'0'}else{'1'}
        $env:DOTNET_EnableAVX=if($profile -eq 'narrow'){'0'}else{'1'}
        $env:DOTNET_EnableHWIntrinsic=if($profile -eq 'scalar'){'0'}else{'1'}
        & $Dotnet (Join-Path $runner 'Aether.Checks.dll') --direct $dest $profile
        if($LASTEXITCODE){throw "Direct solver failed for $profile"}
        $result=Get-Content -LiteralPath "$dest\$profile.json" -Raw|ConvertFrom-Json
        if($result.assembly -ne $report.assembly){throw "Unexpected assembly in $profile"}
    }
}finally{
    foreach($key in $keys){[Environment]::SetEnvironmentVariable($key,$previous[$key])}
}
& $Python -I -B (Join-Path $Root 'bench\direct_audit.py') $dest --report (Join-Path $dest 'result.json')
if($LASTEXITCODE){throw 'Independent energy and path audit failed.'}
