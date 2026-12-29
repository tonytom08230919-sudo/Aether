param([switch]$ChecksOnly)
. (Join-Path $PSScriptRoot 'Env.ps1')
Push-Location $Root
try {
  Invoke-AetherBuild 'checks/Aether.Checks.csproj' 'Release'
  if(!$ChecksOnly){ Invoke-AetherBuild 'engine/Aether.csproj' }
} finally { Pop-Location }
