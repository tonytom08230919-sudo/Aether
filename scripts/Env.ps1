$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$Tools = Join-Path $Root '.tools'
$GodotDir = Join-Path $Tools 'godot\Godot_v4.8-stable_mono_win64'
$Godot = Join-Path $GodotDir 'Godot_v4.8-stable_mono_win64.exe'
$Dotnet = Join-Path $Tools 'dotnet\dotnet.exe'
$Engine = Join-Path $Root 'engine'
$Output = Join-Path $Root 'artifacts'
$env:DOTNET_ROOT = Split-Path $Dotnet
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
$env:PATH = $env:DOTNET_ROOT + ';' + $env:PATH
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:DOTNET_PROCESSOR_COUNT = '4'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
# A fresh CLI home must not register its tools directory in the user's PATH.
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_HOME = Join-Path $Root '.cache\dotnet'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:NUGET_PACKAGES = Join-Path $Root '.cache\nuget'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $Root '.cache\nuget-http'
$env:NUGET_PLUGINS_CACHE_PATH = Join-Path $Root '.cache\nuget-plugins'
$env:NUGET_SCRATCH = Join-Path $Root '.cache\nuget-tmp'
$env:OPENBLAS_NUM_THREADS = '1'
$env:OMP_NUM_THREADS = '2'
$env:PYTHONPATH = Join-Path $Tools 'science'
$env:PYTHONNOUSERSITE = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:GODOT_DISABLE_LEAK_CHECKS = '0'
$env:TEMP = Join-Path $Root '.cache\tmp'
$env:TMP = $env:TEMP
foreach($dir in @($env:TEMP,$env:NUGET_PACKAGES,$env:DOTNET_CLI_HOME,$Output,(Join-Path $Output 'evidence'))){ [IO.Directory]::CreateDirectory($dir) | Out-Null }
if(!(Test-Path -LiteralPath $Dotnet) -or !(Test-Path -LiteralPath $Godot)){throw 'Missing local SDK or engine. Run scripts/Setup.ps1 first.'}
function Invoke-AetherBuild([string] $Project, [string] $Configuration = 'Debug'){
 & $Dotnet build (Join-Path $Root $Project) --nologo --disable-build-servers -m:3 -c $Configuration
 if($LASTEXITCODE -ne 0){throw "Build failed for $Project"}
}
