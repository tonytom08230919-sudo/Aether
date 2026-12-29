#requires -Version 7.4
param([string]$Name='stage6-final-openings',[string]$Source='stage6-final-published',[string]$Horizon='stage6-final-horizon',[string]$Python='python')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Horizon -notmatch '^stage6-[a-zA-Z0-9_-]+$' -or $Name -notmatch '^stage6-[a-zA-Z0-9_-]+$' -or $Source -notmatch '^stage6-[a-zA-Z0-9_-]+$'){throw 'Use an evidence label.'}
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
& $Dotnet (Join-Path $runner 'Aether.Checks.dll') --openings $dest
if($LASTEXITCODE){throw 'Extended integration failed.'}
& $Python -B (Join-Path $Root 'bench\angle_audit.py') $dest (Join-Path $Output "evidence\$Horizon") --report (Join-Path $dest 'result.json')
if($LASTEXITCODE){throw 'Extended orbit audit failed.'}
