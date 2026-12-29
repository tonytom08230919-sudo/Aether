#requires -Version 7.4
param([switch]$Science,[switch]$Offline,[string]$Python='python',[switch]$VerifyOnly)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(!(Test-Path -LiteralPath (Join-Path $root 'engine\Aether.csproj'))){throw 'Run from a complete Aether source tree.'}
$download=Join-Path $root '.cache\downloads'
foreach($dir in @($download,(Join-Path $root '.cache\tmp'),(Join-Path $root '.tools'))){[IO.Directory]::CreateDirectory($dir)|Out-Null}
$packages=@(
@{name='godot.zip';url='https://github.com/godotengine/godot/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip';digest='b541d52f0da14d4e568d1bea2a60f3d3d35fd3598d9ccf18c831ba5b276dadf6';algorithm='SHA256';dest='.tools/godot'},
@{name='sdk.zip';url='https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip';digest='0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282';algorithm='SHA512';dest='.tools/dotnet'},
@{name='templates.zip';url='https://github.com/godotengine/godot/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz';digest='f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd';algorithm='SHA256';dest='.tools/templates'}
)

function Test-AetherPackage([string] $file,$pkg) {
    return (Test-Path -LiteralPath $file) -and (Get-FileHash -Algorithm $pkg.algorithm -LiteralPath $file).Hash -eq $pkg.digest
}
foreach($pkg in $packages){
    $file=Join-Path $download $pkg.name
    $d=Join-Path $root $pkg.dest
    if(!(Test-AetherPackage $file $pkg)){
        if($Offline){throw "Missing or invalid archive $file"}
        $part=$file+'.part'
        try{
            Invoke-WebRequest -Uri $pkg.url -OutFile $part -ConnectionTimeoutSeconds 40 -OperationTimeoutSeconds 1800 -MaximumRetryCount 1
        }catch{
            if($pkg.name -eq 'sdk.zip'){throw}
            $meta=Invoke-RestMethod -Uri 'https://api.github.com/repos/godotengine/godot/releases/tags/4.8-stable'
            $entry=$meta.assets | Where-Object {$_.browser_download_url -eq $pkg.url} | Select-Object -First 1
            if(!$entry){throw}
            Invoke-WebRequest -Uri $entry.url -Headers @{Accept='application/octet-stream'} -OutFile $part -ConnectionTimeoutSeconds 40 -OperationTimeoutSeconds 1800
        }
        if(!(Test-AetherPackage $part $pkg)){throw "Digest mismatch for $part"}
        [IO.File]::Move($part,$file,$true)
    }
    Write-Output "Verified $($pkg.name)"
    if($VerifyOnly){continue}
    if($pkg.name -eq 'templates.zip'){
        $zip=[IO.Compression.ZipFile]::OpenRead($file)
        try{
            [IO.Directory]::CreateDirectory($d)|Out-Null
            foreach($entry in $zip.Entries){
                if($entry.Name -match '^(windows_(debug|release)_x86_64.*\.exe|version\.txt)$'){
                    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $d $entry.Name),$true)
                }
            }
        }finally{$zip.Dispose()}
    }else{[IO.Compression.ZipFile]::ExtractToDirectory($file,$d,$true)}
    if($pkg.name -eq 'godot.zip'){
        [IO.File]::WriteAllText((Join-Path $d 'Godot_v4.8-stable_mono_win64\_sc_'),'')
    }
}
if($VerifyOnly){return}
. (Join-Path $PSScriptRoot 'Env.ps1')
& $Dotnet --version
if($LASTEXITCODE){throw 'Cannot run the private .NET SDK'}
if($Science){
    $env:PIP_DISABLE_PIP_VERSION_CHECK='1'
    $env:PIP_CACHE_DIR=Join-Path $root '.cache\pip'
    $pipArgs=@('-B','-m','pip','install','--target',(Join-Path $Tools 'science'),'--only-binary=:all:','--no-compile','--retries','2','--timeout','60','-r',(Join-Path $root 'bench\requirements.txt'))
    if($Offline){$pipArgs+=@('--no-index','--find-links',$download)}
    else{
        $p=[System.Net.WebRequest]::GetSystemWebProxy().GetProxy([uri]'https://pypi.org')
        if($p -and $p.Host -ne 'pypi.org'){$env:HTTPS_PROXY=$p.AbsoluteUri}
    }
    & $Python @pipArgs
    if($LASTEXITCODE){throw "Could not install optional reference dependencies for $Python."}
}
Write-Output 'Aether private environment ready.'
