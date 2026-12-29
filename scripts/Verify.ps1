param(
 [ValidateSet('flow','physics','screens','export','perf','clip','labclip','still','compare','particles','lab','stress','interval','compatibility','profile','playback','observer','workspace','restore6','guide','history','builder','encounterclip','restore3','classroom','laws','lawlesson','restore4','lawclip','plates','art','scale','sharing','restore5','artclip','artperf','orbitloop')][string]$Mode='flow',
 [string]$Target='Aether-v060',[string]$Size='1600x940',[string]$Name='',[int]$Duration=60,
 [switch]$Editor,[switch]$Pause,[switch]$Planar,[string]$Scene='haven',[string]$Source='',[switch]$FixedCanvas,[switch]$RenderSize
)
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Target -notmatch '^[a-zA-Z0-9_-]+$' -or $Size -notmatch '^\d{3,4}x\d{3,4}$' -or $Scene -notmatch '^[a-z]+$'){throw 'Unexpected target, size or scene.'}
if(!$Name){$Name=$Mode+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss')}
if($Name -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Use a test label with ASCII letters, digits or underscores.'}
$dest=Join-Path $Output "evidence\$Name"
if(Test-Path -LiteralPath $dest){throw "Evidence already exists. Choose another name. $dest"}
[IO.Directory]::CreateDirectory($dest)|Out-Null
$log=Join-Path $dest 'godot.log'
$native=@('--disable-crash-handler','--windowed','--position','-24000,-24000','--audio-driver','Dummy','--log-file',('"{0}"' -f $log))
if($Mode -in @('perf','profile')){$Size='2560x1440';$native+=@('--borderless','--disable-vsync','--max-fps','120')}
if($Mode -in @('stress','artperf')){$Size='2560x1440';$native+=@('--borderless','--disable-vsync','--max-fps','120')}
if($Mode -in @('clip','labclip','encounterclip','lawclip','artclip')){$native+=@('--max-fps','48')}
if($FixedCanvas -and ($Editor -or $Mode -notin @('encounterclip','lawclip','artclip') -or $Size -ne '1920x1080')){
    throw 'FixedCanvas applies to 1920x1080 recordings from a published app.'
}
$native+=@('--resolution',$(if($FixedCanvas){'1280x720'}else{$Size}))
if($Editor){
    $exe=$Godot;$working=$Engine
    $native+=@('--path',('"{0}"' -f $Engine))
}else{
    $working=Join-Path $Root "dist\$Target";$exe=Join-Path $working 'Aether.exe'
    Remove-Item Env:DOTNET_ROOT,Env:DOTNET_ROOT_X64 -ErrorAction SilentlyContinue
    $env:PATH=($env:PATH.Split(';')|Where-Object {$_ -ne (Split-Path $Dotnet)}) -join ';'
}
if(!(Test-Path -LiteralPath $exe)){throw "No launchable application at $exe"}
if($FixedCanvas){
    # Windows can clamp the initial size even for a borderless test window.
    # Keep the capture at native resolution, scaling only the hidden window.
    # Use a private copy so the real application never loads the override.
    $snapshot=Join-Path $Root ".cache\capture-$Name"
    if(Test-Path -LiteralPath $snapshot){throw 'Use a new recording name.'}
    Copy-Item -LiteralPath $working -Destination $snapshot -Recurse
    $hashes=[ordered]@{}
    foreach($file in Get-ChildItem -LiteralPath $working -Recurse -File){
        $rel=[IO.Path]::GetRelativePath($working,$file.FullName)
        $hashes[$rel]=(Get-FileHash -LiteralPath $file.FullName).Hash
        if((Get-FileHash -LiteralPath (Join-Path $snapshot $rel)).Hash -ne $hashes[$rel]){throw "Copy failed: $rel"}
    }
    $working=$snapshot
    $exe=Join-Path $working 'Aether.exe'
    $canvas=@('config_version=5','[display]','window/size/viewport_width=1920','window/size/viewport_height=1080',
        'window/stretch/mode="viewport"','window/stretch/aspect="keep"')
    $canvas | Set-Content -LiteralPath (Join-Path $working 'override.cfg') -Encoding utf8NoBOM
    [ordered]@{settings=$canvas;files=$hashes} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $dest 'canvas.json') -Encoding utf8NoBOM
}
$argsUser=@('--',"--verify=$Mode",('--out="{0}"' -f $dest),('--data="{0}\data"' -f $dest),"--scene=$Scene","--duration=$Duration")
if($RenderSize){
    if($FixedCanvas){throw 'Choose one canvas method.'}
    $argsUser+="--canvas=$Size"
}
if($Pause){$argsUser+='--pause'}
if($Planar){$argsUser+='--planar'}
if($Mode -in @('restore3','restore4','restore5','restore6')){
    if($Source){
        if($Source -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Use an evidence label for the source project.'}
        $sourceFile=if($Mode -eq 'restore6'){'cursor.aether'}else{'accepted.aether'}
        $saved=Join-Path $Output "evidence\$Source\$sourceFile"
    }elseif($Mode -eq 'restore6'){$saved=Join-Path $working 'Examples\时间轴 · 合并前回放.aether'}
    elseif($Mode -eq 'restore5'){$saved=Join-Path $working 'Examples\穿过光环 · 两次尝试.aether'}
    elseif($Mode -eq 'restore4'){$saved=Join-Path $working 'Examples\定律对照 · 四组同初态.aether'}
    else{$saved=Join-Path $working 'Examples\相遇与合并 · 双时间线.aether'}
    if(!(Test-Path -LiteralPath $saved)){throw 'Missing restore archive.'}
    if($Mode -in @('restore5','restore6')){
        $movename=if($Mode -eq 'restore6'){'回放'}else{'解法'}
        $moved=Join-Path $dest "独立资料夹 乙\新路径 · $movename.aether"
        [IO.Directory]::CreateDirectory((Split-Path $moved))|Out-Null
        Copy-Item -LiteralPath $saved -Destination $moved
        if((Get-FileHash -LiteralPath $moved).Hash -ne (Get-FileHash -LiteralPath $saved).Hash){ throw 'Portable copy mismatch' }
        $saved=$moved
    }
    $argsUser+=('"'+$saved+'"')
}
if($Mode -eq 'compatibility'){
    $legacy=Join-Path $Root 'checks\fixtures\四宇宙 · 百周期.aether'
    if(!(Test-Path -LiteralPath $legacy)){throw 'This check requires the original v0.1.0 example.'}
    $argsUser+=('--legacy="{0}"' -f $legacy)
    $legacy2=Join-Path $Root 'checks\fixtures\区间复算 · 三段.aether'
    if(!(Test-Path -LiteralPath $legacy2)){throw 'This check requires the original v0.2.0 example.'}
    $argsUser+=('--legacy2="{0}"' -f $legacy2)
    $legacy3=Join-Path $Root 'checks\fixtures\相遇与合并 · 双时间线.aether'
    if(!(Test-Path -LiteralPath $legacy3)){throw 'This check requires the original v0.3.0 example.'}
    $argsUser+=('--legacy3="{0}"' -f $legacy3)
    $legacy4=Join-Path $Root 'checks\fixtures\定律对照 · 四组同初态.aether'
    if(!(Test-Path -LiteralPath $legacy4)){throw 'This check requires the original v0.4.0 example.'}
    $argsUser+=('--legacy4="{0}"' -f $legacy4)
    $legacy5=Join-Path $Root 'checks\fixtures\穿过光环 · 两次尝试.aether'
    if(!(Test-Path -LiteralPath $legacy5)){throw 'This check requires the original v0.5.0 example.'}
    $argsUser+=('--legacy5="{0}"' -f $legacy5)
}
$p=Start-Process -FilePath $exe -ArgumentList ($native+$argsUser) -WorkingDirectory $working -PassThru -WindowStyle Hidden -RedirectStandardError "$log.err" -RedirectStandardOutput "$log.stdout"
$waitLimit=if($Mode -in @('lawclip','artclip','orbitloop')){720000}elseif($Mode -in @('stress','artperf')){900000}else{240000}
if(!$p.WaitForExit($waitLimit)){
    if((Get-Process -Id $p.Id -ErrorAction SilentlyContinue).Path -eq $exe){$p.Kill()}
    throw 'Aether instance timed out'
}
Get-Content -LiteralPath $log -Tail 12
if($p.ExitCode -ne 0 -or (Select-String -LiteralPath $log,"$log.err","$log.stdout" -Pattern '^ERROR:|^WARNING:|CHECK FAILED|Unhandled exception' -Quiet)){throw "Inspect $log"}
if($Mode -eq 'still'){
    if(!(Test-Path -LiteralPath (Join-Path $dest 'view.png'))){throw 'No photo'}
}else{
    $result=Get-Content -LiteralPath (Join-Path $dest 'result.json') -Raw -Encoding utf8 | ConvertFrom-Json
    if(!$result.passed){throw $result.error}
    if(($RenderSize -or $Mode -in @('encounterclip','lawclip','artclip')) -and $result.viewport -ne ('('+$Size.Replace('x',', ')+')')){
        throw "The OS resized the test window to $($result.viewport) instead of $Size. Preserve this capture and retry with a new label."
    }
}
Write-Output "Passed $Mode. Evidence at $dest"
