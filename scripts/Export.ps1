param([string]$Target='Aether-v060', [switch]$Offline,[string]$ChecksName='stage6-final-core',[string]$FixtureName='stage6-final-portability')
. (Join-Path $PSScriptRoot 'Env.ps1')
. (Join-Path $PSScriptRoot 'ReleaseData.ps1')
if ($Target -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Invalid build name.'}
if ($Target -match '^Aether-v0(10|20|30|40|50)'){throw 'Earlier releases are read-only.'}
$dest=Join-Path $Root "dist\$Target"
$runtime=Join-Path $dest 'data_Aether_windows_x86_64'
[IO.Directory]::CreateDirectory($dest) | Out-Null
Push-Location $Root
try{
    $argsPublish=@('publish','engine/Aether.csproj','-r','win-x64','-c','ExportRelease','--self-contained','true','-p:GodotTargetPlatform=windows','-p:DebugType=None','-p:DebugSymbols=false','--disable-build-servers','-m:3','-o',$runtime)
    if($Offline){$argsPublish+='--no-restore'}
    & $Dotnet @argsPublish
    if($LASTEXITCODE -ne 0){throw "publish exit $LASTEXITCODE"}
    Copy-Item -LiteralPath (Join-Path $Tools 'templates\windows_release_x86_64.exe') -Destination (Join-Path $dest 'Aether.exe') -Force
    $pack=Join-Path $dest 'Aether.pck'
    $arguments=@('--headless','--disable-crash-handler','--path',('"{0}"' -f $Engine),'--script',('"{0}"' -f (Join-Path $Root 'scripts\Pack.gd')),'--log-file',('"{0}"' -f (Join-Path $Output 'pack.log')),'--',('"{0}"' -f $pack))
    $job=Start-Process -FilePath $Godot -ArgumentList $arguments -WorkingDirectory $Engine -PassThru -WindowStyle Hidden
    if(!$job.WaitForExit(60000)){throw 'Pack timeout'}
    Get-Content -LiteralPath (Join-Path $Output 'pack.log') -Encoding utf8 -Tail 18
    if($job.ExitCode -ne 0 -or !(Test-Path -LiteralPath $pack)){throw "PCK exit $($job.ExitCode)"}
    $notices=Join-Path $dest 'Notices'
    $runtimeVersion=[IO.Path]::GetFileName((Get-ChildItem -LiteralPath (Join-Path $env:NUGET_PACKAGES 'microsoft.netcore.app.runtime.win-x64') -Directory | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1).FullName)
    $microsoft=Join-Path $env:NUGET_PACKAGES "microsoft.netcore.app.runtime.win-x64\$runtimeVersion"
    foreach($filename in @('LICENSE.TXT','THIRD-PARTY-NOTICES.TXT')){
        Copy-Item -LiteralPath (Join-Path $microsoft $filename) -Destination (Join-Path $notices "dotnet-$filename") -Force
    }
    Copy-AetherReleaseData $dest $ChecksName $FixtureName
    Write-Output "Ready: $dest"
} finally { Pop-Location }
