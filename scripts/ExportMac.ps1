#requires -Version 7.4
param(
    [string]$ChecksName='stage6-final-core',[string]$FixtureName='stage6-final-portability',
    [string]$Target='Aether-v060',[string]$Label='Aether-v060-macOS-arm64-test',[string]$Python='python'
)
. (Join-Path $PSScriptRoot 'Env.ps1')
. (Join-Path $PSScriptRoot 'ReleaseData.ps1')
if($Label -match '^Aether-v0(10|20|30|40|50)'){throw 'Earlier releases are read-only.'}
if($Label -notmatch '^[a-zA-Z0-9_-]+-macOS-arm64-[a-zA-Z0-9_-]+$' -or $Target -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Choose a unique Mac label and Windows target.'}
# Work in a fresh copy: the editor creates import metadata, platform lock files and generated scenes.
$build=Join-Path $Root ('.cache\mac-'+[Guid]::NewGuid().ToString("N"))
$app=Join-Path $build 'engine'
$data=Join-Path $build 'extras'
$report=Join-Path $Output "evidence\$Label"
$archive=Join-Path $Root "dist\$Label.zip"
$templates=Join-Path $GodotDir 'editor_data\export_templates\4.8.stable.mono'
foreach($dir in @($app,$data,$report,$templates,"$build\core","$data\Notices")){[IO.Directory]::CreateDirectory($dir)|Out-Null}
$source=Join-Path $Root '.cache\downloads\templates.zip'
if((Get-FileHash -Algorithm SHA256 -LiteralPath $source).Hash -ne 'f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd'){throw 'Template digest mismatch.'}
$zip=[IO.Compression.ZipFile]::OpenRead($source)
try{
    [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('templates/macos.zip'),(Join-Path $templates 'macos.zip'),$true)
}finally{$zip.Dispose()}
Copy-Item -LiteralPath "$Root\global.json","$Root\Directory.Build.props" -Destination $build
[xml]$nuget=Get-Content -LiteralPath "$Root\NuGet.Config" -Raw
$nuget.configuration.packageSources.add[0].value=Join-Path $GodotDir 'GodotSharp\Tools\nupkgs'
$nuget.Save("$build\NuGet.Config")
Copy-Item -Path "$Root\core\*.cs","$Root\core\*.csproj","$Root\core\packages.lock.json" -Destination "$build\core"
Copy-Item -Path "$Engine\*.cs","$Engine\*.csproj","$Engine\*.sln","$Engine\*.svg","$Engine\*.tscn","$Engine\project.godot","$Engine\packages.lock.json" -Destination $app
[IO.Directory]::CreateDirectory("$app\shaders")|Out-Null
Copy-Item -Path "$Engine\shaders\*.gdshader","$Engine\shaders\*.gdshaderinc" -Destination "$app\shaders"
Copy-Item -LiteralPath "$Engine\plates" -Destination "$app\plates" -Recurse -Force
@'
<Project>
  <PropertyGroup Condition="'$(Configuration)' == 'ExportRelease'">
    <DebugType>none</DebugType>
    <DebugSymbols>false</DebugSymbols>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath "$build\Directory.Build.targets" -Encoding utf8NoBOM
@'
[preset.0]
name="macOS"
platform="macOS"
runnable=true
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter="*.gdshader,*.gdshaderinc"
exclude_filter="packages.lock.json"
export_path=""
script_export_mode=1

[preset.0.options]
binary_format/architecture="arm64"
application/name="Aether"
application/bundle_identifier="lab.aether.orbits"
application/short_version="0.6.0"
application/version="600"
application/high_res=true
application/icon="res://aether.svg"
codesign/codesign=1
notarization/notarization=0
dotnet/include_debug_symbols=false
dotnet/include_scripts_content=false
dotnet/embed_build_outputs=false
'@ | Set-Content -LiteralPath "$app\export_presets.cfg" -Encoding utf8NoBOM
Copy-AetherReleaseData $data $ChecksName $FixtureName
Copy-Item -LiteralPath "$Root\dist\$Target\Notices\Godot.txt" -Destination "$data\Notices"
$runtime=Join-Path $env:NUGET_PACKAGES 'microsoft.netcore.app.runtime.osx-arm64\10.0.16'
$log=Join-Path $report 'export.log'
$raw=Join-Path $build 'application.zip'
Push-Location $app
try{
    & $Dotnet build Aether.csproj -c Debug --disable-build-servers -m:3
    if($LASTEXITCODE){throw 'Cannot compile Mac staging project'}
    $opts=@('--headless','--disable-crash-handler','--recovery-mode','--path',('"{0}"' -f $app),'--log-file',('"{0}"' -f $log),'--verbose','--export-release','macOS',('"{0}"' -f $raw))
    $job=Start-Process -FilePath $Godot -ArgumentList $opts -WorkingDirectory $app -WindowStyle Hidden -PassThru -RedirectStandardError "$log.err" -RedirectStandardOutput "$log.stdout"
    if(!$job.WaitForExit(300000)){if(!$job.HasExited){$job.Kill()};throw "Mac export timed out. $log"}
    if($job.ExitCode -ne 0 -or !(Test-Path -LiteralPath $raw)){throw "Mac export failed, inspect $log"}
    $lines=Get-Content -LiteralPath $log -Encoding utf8
    $done=[Array]::IndexOf($lines,'[ DONE ] export')
    if($done -lt 0){throw "Exporter did not finish: $log"}
    for($i=0;$i -lt $lines.Length;$i++){
        if($lines[$i] -match '^ERROR:|^WARNING:'){
            if($i -gt $done -and $lines[$i] -like 'ERROR: Unable to start the timer*' -and ($lines[($i+1)..($i+6)] -match 'HotReloadAssemblyWatcher')){
                Write-Warning 'Godot editor hot-reload timer reported a shutdown error after export. See export.log.'
            }else{throw "Check $log - $($lines[$i])"}
        }
    }
} finally {Pop-Location}
foreach($file in @('LICENSE.TXT','THIRD-PARTY-NOTICES.TXT')){
    Copy-Item -LiteralPath "$runtime\$file" -Destination "$data\Notices\dotnet-$file"
}
Copy-Item -LiteralPath "$Root\docs\macOS.md","$PSScriptRoot\Mac.command" -Destination $data
$tmp=Join-Path $build 'verified.zip'
& $Python -B "$PSScriptRoot\MacBundle.py" $tmp --source $raw --data $data --report "$report\structure.json"
if($LASTEXITCODE){throw 'Invalid Mac bundle.'}
[IO.File]::Move($tmp,$archive,$true)
$h=(Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($archive+'.sha256',$h+'  '+[IO.Path]::GetFileName($archive)+[Environment]::NewLine)
Write-Output "Mac test package ready, physical device check still required: $archive"
