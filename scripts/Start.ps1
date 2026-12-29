param([switch]$NoBuild,[string]$Scene='haven',[switch]$Planar,[switch]$Paused)
. (Join-Path $PSScriptRoot 'Env.ps1')
Push-Location $Root
try{
    if(!$NoBuild){Invoke-AetherBuild 'engine/Aether.csproj'}
    if($Scene -notmatch '^[a-z]+$'){throw 'Invalid scenario ID.'}
    $cli=@('--path',('"{0}"' -f $Engine),'--',("--scene="+$Scene),('--data="{0}"' -f (Join-Path $Output 'development')))
    if($Planar){$cli+='--planar'}
    if($Paused){$cli+='--pause'}
    Start-Process -FilePath $Godot -ArgumentList $cli -WorkingDirectory $Engine -WindowStyle Normal
}finally{Pop-Location}
