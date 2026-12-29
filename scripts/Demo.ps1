#requires -Version 7.4
# Encode the actual app's frames. No interpolated frames or overlays.
param([string]$Prefix='stage5-final',[string]$Report='stage5-delivery',[string]$Encoder='',[string]$Python='python')
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Prefix -notmatch '^stage5-[a-zA-Z0-9_-]+$' -or $Report -notmatch '^stage5-[a-zA-Z0-9_-]+$'){throw 'Use a stage 5 label.'}
if(!$Encoder){
    $toolsFound=@(Get-ChildItem -LiteralPath (Join-Path $Tools 'science\imageio_ffmpeg\binaries') -Filter 'ffmpeg-win-x86_64-*.exe' -File)
    if($toolsFound.Count -ne 1){throw 'Use Setup.ps1 -Science or specify the FFmpeg executable via -Encoder.'}
    $Encoder=$toolsFound[0].FullName
}
$dst=Join-Path $Output "evidence\$Report"
[IO.Directory]::CreateDirectory($dst)|Out-Null
function Get-AetherCapture([string]$Mode){
    $dir=Join-Path $Output "evidence\$Prefix-$Mode"
    $result=Get-Content -LiteralPath (Join-Path $dir 'result.json') -Encoding utf8 -Raw|ConvertFrom-Json
    if(!$result.passed -or $result.run -ne $Mode){throw "Capture did not finish: $Mode"}
    if($Mode -eq 'artclip' -and $result.viewport -ne '(1920, 1080)'){throw 'Record at 1920x1080 with -FixedCanvas.'}
    return $dir
}
$studio=Get-AetherCapture 'artclip'
$loop=Get-AetherCapture 'orbitloop'
$export=Get-AetherCapture 'export'
$art=Get-AetherCapture 'art'
function Test-AetherMedia($File,$LogName,$Size,$Count,$Duration){
    $log=Join-Path $dst "$LogName.log"
    & $Encoder -hide_banner -nostdin -threads 3 -xerror -nostats -i $File -map 0:v:0 -f null - 2>&1 | Out-File -FilePath $log -Encoding utf8
    if($LASTEXITCODE){throw "Media decode failed. Inspect $log"}
    $reportText=Get-Content -LiteralPath $log -Raw -Encoding utf8
    if($reportText -notmatch ("Video:.*?\b"+$Size+"\b") -or $reportText -notmatch ("frame=\s*"+$Count+"\b")){
        throw "Unexpected dimensions or frame count. Inspect $log"
    }
    if($Duration -and ($reportText -notmatch ('Duration: 00:'+$Duration+'\.00') -or $reportText -notmatch '\b30 fps\b' -or $reportText -match 'Stream #.*?\bAudio:')){
        throw "Unexpected duration, audio or frame rate. Inspect $log"
    }
    Get-Content -LiteralPath $log | Select-String 'Video:|frame=|Duration:'
}
function Export-AetherMovie($Folder,$Src,$Dest,$Title,$Size,$Frames,$Duration,$Tile,$Quality,[switch]$Turn){
    $mp4=Join-Path $Root "dist\$Dest"
    $out=Join-Path $Folder 'final.mp4'
    $extra=@(if($Turn){'--loop'})
    & $Python -B "$Root\bench\media_audit.py" $Encoder "$Folder\$Src" $Size $Frames "$Folder\source.json" @extra
    if($LASTEXITCODE){throw "Native recording check failed: $Src"}
    & $Encoder -hide_banner -loglevel error -nostdin -threads 3 -xerror -i "$Folder\$Src" -an -filter_threads 2 -vf 'scale=out_color_matrix=bt709:in_range=full:out_range=tv,format=yuv420p,setsar=1' -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v libx264 -preset fast -crf $Quality -threads 6 -movflags +faststart -metadata "title=$Title" -y $out
    if($LASTEXITCODE){throw 'H.264 encoding failed'}
    & $Encoder -hide_banner -loglevel error -nostdin -threads 2 -i $out -vf "$Tile" -frames:v 1 -update 1 -y "$Folder\preview.png"
    if($LASTEXITCODE){throw 'Preview failed'}
    Test-AetherMedia $out $Dest $Size $Frames $Duration
    & $Python -B "$Root\bench\media_audit.py" $Encoder $out $Size $Frames "$Folder\encoded.json" @extra
    if($LASTEXITCODE){throw "Encoded recording check failed: $Dest"}
    Copy-Item -LiteralPath $out -Destination $mp4 -Force
    $hash=(Get-FileHash -LiteralPath $mp4).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText($mp4+'.sha256',$hash+'  '+$Dest+[Environment]::NewLine)
    Write-Output $hash
}
Export-AetherMovie $studio 'studio.avi' 'Aether-v050-演示.mp4' 'Aether 0.5.0 · 从星团到轨道艺术' '1920x1080' 2700 '01:30' 'fps=1/3,scale=360:202:flags=lanczos,tile=5x6:padding=4:margin=4:color=0x081321' 15
Export-AetherMovie $loop 'loop.avi' 'Aether-v050-环绕壁纸.mp4' 'Aether · 琉璃天球' '3840x2160' 720 '00:24' 'fps=1/2,scale=420:236:flags=lanczos,tile=3x4:padding=4:margin=4:color=0x081321' 14 -Turn
Test-AetherMedia "$export\film.avi" 'film.avi' '1080x1920' 60 '00:02'
Test-AetherMedia "$export\photo.png" 'photo.png' '3840x2160' 1 ''
& $Python -B "$Root\bench\media_audit.py" $Encoder "$art\flat.avi" '1080x1080' 30 "$art\flat.json" --loop
if($LASTEXITCODE){throw 'Orthographic loop check failed.'}
