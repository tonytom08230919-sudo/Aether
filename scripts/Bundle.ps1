param([string]$Target='Aether-v060',[string]$Label='Aether-v060-Windows-x64',[switch]$NoArchive)
. (Join-Path $PSScriptRoot 'Env.ps1')
if($Target -notmatch '^[a-zA-Z0-9_-]+$' -or $Label -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Simple name expected.'}
if($Label -match '^Aether-v0(10|20|30|40|50)'){throw 'Earlier releases are read-only.'}
$src=Join-Path $Root "dist\$Target"
$bundle=Join-Path $Root 'dist'
$parts=@('Aether.exe','Aether.pck','data_Aether_windows_x86_64\Aether.dll','data_Aether_windows_x86_64\Aether.Physics.dll','Notices\Godot.txt','Examples\四宇宙 · 百周期.aether','快速开始.txt','实验手册.html')
if($Target -like 'Aether-v060*'){
    $parts+=@('Examples\时间轴 · 合并前回放.aether','Examples\天体观测 · 任意配对.aether')
    $parts+=@('Examples\穿过光环 · 两次尝试.aether','Examples\穿过光环 · 空白题目.aether','Examples\日冕花 · 进动长曝光.aether','Examples\自引力星团 · 2048 颗.aether','solution_audit.py')
    $parts+=@('Examples\定律对照 · 四组同初态.aether','Examples\相遇与合并 · 双时间线.aether','collision_audit.py')
    $parts+=@('Notices\dotnet-LICENSE.TXT','Notices\dotnet-THIRD-PARTY-NOTICES.TXT','Examples\区间复算 · 三段.aether',
        'replay.py','Portability\continuation.aether','Portability\reference.json')
}
foreach($part in $parts){
    if(!(Test-Path -LiteralPath (Join-Path $src $part))){throw "Missing release file $part"}
}
function New-AetherArchive([string]$BasePath,[string[]]$Items,[string]$FileName,[string]$Folder){
    $temp=$FileName+".tmp"
    $z=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($entry in $Items){
            $relative=[IO.Path]::GetRelativePath($BasePath,$entry).Replace('\','/')
            if($relative.StartsWith('..')){throw 'Outside archive root.'}
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$entry,"$Folder/$relative",[IO.Compression.CompressionLevel]::Optimal)|Out-Null
        }
    }finally{$z.Dispose()}
    $verify=[IO.Compression.ZipFile]::OpenRead($temp)
    try{
        if($verify.Entries.Count -ne $Items.Length){throw 'Entry count mismatch'}
        foreach($entry in $verify.Entries){
            $stream=$entry.Open()
            try{$stream.CopyTo([IO.Stream]::Null)}finally{$stream.Dispose()}
        }
    }finally{$verify.Dispose()}
    [IO.File]::Move($temp,$FileName,$true)
    $hash=Get-FileHash -Algorithm SHA256 -LiteralPath $FileName
    [IO.File]::WriteAllText($FileName+'.sha256',$hash.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($FileName)+[Environment]::NewLine)
    $hash
}
$source=foreach($dir in @('bench','core','checks','engine','scripts')){
    Get-ChildItem -LiteralPath (Join-Path $Root $dir) -Recurse -File | Where-Object {
        $_.FullName -notmatch '\\(\.godot|bin|obj|\.vs|__pycache__)\\' -and
        $_.Extension -notin @('.tmp','.log','.user','.bak','.key','.pem','.pfx','.p12') -and
        $_.Name -notlike '.env*' -and ($_.Extension -ne '.aether' -or $_.DirectoryName -eq (Join-Path $Root 'checks\fixtures'))
    } | Select-Object -ExpandProperty FullName
}
# Only public, current documentation belongs in a distributable source archive.
foreach($doc in @('快速开始.txt','macOS.md','复核步骤.txt','第六阶段交接.md','images/workspace.png','images/timeline.png')){
    $source+=(Get-Item -LiteralPath (Join-Path $Root "docs/$doc") -ErrorAction Stop).FullName
}
$source+=Get-ChildItem -LiteralPath $Root -Force -File | Where-Object {$_.Name -in @('global.json','.gitattributes','.gitignore','NuGet.Config','Directory.Build.props','README.md')} | Select-Object -ExpandProperty FullName
New-AetherArchive $Root $source (Join-Path $bundle ($Label+'-source.zip')) 'Aether'
if(!$NoArchive){
    $files=Get-ChildItem -LiteralPath $src -Recurse -File | Select-Object -ExpandProperty FullName
    New-AetherArchive $src $files (Join-Path $bundle ($Label+'.zip')) 'Aether'
}
