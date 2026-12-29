#requires -Version 5.1
# Run the copy in a trusted, extracted Review folder. No SDK or source tree needed.
# Keep the Windows ZIP intact. All outputs go to a new local folder.
[CmdletBinding()]
param([string]$WindowsZip, [string]$OutputDirectory, [switch]$IncludeFrames)
$ErrorActionPreference = 'Stop'

function Read-AetherJson([string]$File) {
    Get-Content -LiteralPath $File -Raw -Encoding UTF8 | ConvertFrom-Json
}
function Get-AetherDigest([string]$File) {
    (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant()
}
if (!$WindowsZip) { $WindowsZip = Join-Path $PSScriptRoot '..\Aether-v060-Windows-x64.zip' }
$zip = (Get-Item -LiteralPath $WindowsZip).FullName
$inventory = Read-AetherJson (Join-Path $PSScriptRoot 'manifest.json')
foreach ($key in @('results/unpacked/result.json', 'shared.aether', 'SecondDevice.ps1')) {
    if ((Get-AetherDigest (Join-Path $PSScriptRoot $key)) -ne $inventory.$key) {
        throw "The review file differs from its manifest: $key"
    }
}
$build = Read-AetherJson (Join-Path $PSScriptRoot 'results\unpacked\result.json')
if (!$build.passed -or (Get-AetherDigest $zip) -ne $build.binary) {
    throw 'Use the matching Windows ZIP. No application has been launched.'
}

if (!$OutputDirectory) {
    $OutputDirectory = Join-Path $PSScriptRoot ('device-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
$work = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $work) { throw "Use a new output folder. Already exists: $work" }
Write-Output "Local output: $work"
New-Item -ItemType Directory -Path $work | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $work)
$app = Join-Path $work 'Aether'
$exe = Join-Path $app 'Aether.exe'
$project = Join-Path $work 'from another profile.aether'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'shared.aether') -Destination $project
$record = [ordered]@{
    schema='aether-device-v1'; passed=$false; started=[DateTime]::UtcNow.ToString('o'); binary=$build.binary
    project=$inventory.'shared.aether'; includeFrames=[bool]$IncludeFrames; tests=[ordered]@{}
}
function Save-AetherReport {
    $record | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $work 'device.json') -Encoding UTF8
}
function Invoke-AetherDeviceCheck([string]$Mode) {
    $out = Join-Path $work $Mode
    [IO.Directory]::CreateDirectory($out) | Out-Null
    $log = Join-Path $out 'godot.log'
    $isTimed = $Mode -in @('stress','artperf')
    $isFixture = $Mode -eq 'portability'
    $options = @('--disable-crash-handler','--log-file',('"{0}"' -f $log))
    if ($isFixture) {
        $options += @('--headless')
    } else {
        $options += @('--windowed','--position','-24000,-24000','--audio-driver','Dummy')
        if ($isTimed) {
            $options += @('--resolution','2560x1440','--borderless','--disable-vsync','--max-fps','120')
        } else {
            $options += @('--resolution','1280x720','--max-fps','80')
        }
    }
    $options += @('--',"--verify=$Mode",('--out="{0}"' -f $out),('--data="{0}\data"' -f $out))
    if ($isFixture) { $options += @(('--fixture="{0}\Portability"' -f $app),('--examples5="{0}\Examples"' -f $app),('--examples6="{0}\Examples"' -f $app)) }
    if ($Mode -eq 'restore6') { $options += @('"{0}\playback\cursor.aether"' -f $work) }
    if ($Mode -eq 'restore5') { $options += @('"{0}"' -f $project) }
    if ($Mode -eq 'stress') { $options += '--duration=30' }
    if ($Mode -eq 'artperf') { $options += '--duration=18' }
    Write-Output "Running $Mode"
    $process = Start-Process -FilePath $exe -WorkingDirectory $app -WindowStyle Hidden -ArgumentList $options -PassThru -RedirectStandardError "$out\host.err" -RedirectStandardOutput "$out\host.stdout"
    $timeout = if ($isTimed) { 1200000 } else { 300000 }
    if (!$process.WaitForExit($timeout)) {
        if (!$process.HasExited) { $process.Kill() }
        throw "Timed out in $out"
    }
    $process.WaitForExit()
    if ($process.ExitCode -or (Select-String -LiteralPath $log,"$out\host.err","$out\host.stdout" -Pattern '^ERROR:|^WARNING:|CHECK FAILED|Unhandled exception' -Quiet)) {
        throw "Inspect the application logs in $out"
    }
    $r = Read-AetherJson "$out\result.json"
    if (!$r.passed) { throw "Incomplete check in $out" }
    if ($isFixture) {
        $studio = Read-AetherJson "$out\studio.json"
        $playback = Read-AetherJson "$out\playback.json"
        if (!$playback.passed -or $playback.rows.Count -ne 2) { throw 'Timeline continuation failed.' }
        if (!$studio.passed -or $studio.rows.Count -ne 4 -or $r.observations.Count -ne 20) { throw 'Continuation failed.' }
        $record.tests[$Mode] = @{platform=$r.platform; observations=$r.observations.Count; examples=($studio.rows.Count+$playback.rows.Count)}
    } else {
        if ($r.run -ne $Mode -or !$r.inputIsolated -or !$r.unfocusable -or !$r.checks.Count) { throw "Check isolation or result in $out" }
        $record.tests[$Mode] = @{checks=$r.checks.Count; viewport=$r.viewport; gpu=$r.gpu; renderer=$r.renderer}
    }
    if ($Mode -eq 'restore5') {
        $restore = Read-AetherJson "$out\restore.json"
        $copies = @(Get-ChildItem -LiteralPath "$out\data\Universes" -File -Filter '*.aether')
        if ($r.checks.Count -ne 9 -or $restore.step -ne 2217 -or $restore.goal -ne 0.02 -or $restore.count -ne 6 -or $copies.Count -ne 1 -or (Get-AetherDigest $project) -ne $record.project) {
            throw 'Challenge replay, saved branch or original project mismatch.'
        }
        $edited = Join-Path $work 'return.aether'
        Copy-Item -LiteralPath $copies[0].FullName -Destination $edited
        $record.rewind = $restore
        $record.edited = Get-AetherDigest $edited
    }
    if ($Mode -eq 'scale') {
        $review = Read-AetherJson "$out\review.json"
        if ($review.benchmark.Targets -ne 2048 -or $review.benchmark.Direct.Milliseconds.Count -ne 3 -or $review.benchmark.Tree.Milliseconds.Count -ne 3) {
            throw 'Missing solver timing trials.'
        }
        $record.benchmark = $review.benchmark
    }
    if ($isTimed) {
        $reading = Read-AetherJson "$out\scale.json"
        $expected = if ($Mode -eq 'stress') { 13 } else { 6 }
        if ($reading.rows.Count -ne $expected -or $reading.resolution -ne '(2560, 1440)' -or $reading.client -ne $reading.resolution -or $reading.texture -ne $reading.resolution -or $reading.quality -ne 1) {
            throw 'Incomplete or resized timing run.'
        }
        $record.tests[$Mode].surface = $reading | Select-Object resolution,display,dpi,scale,quality,cores
        $summary = foreach ($row in $reading.rows) {
            if (!$row.unchanged -or $row.requested -le 0 -or $row.steps -le 0) { throw "Invalid acquisition in $out" }
            $gap = [math]::Abs($row.actual / $row.requested - 1)
            [pscustomobject]@{
                scene=$row.experiment; frames=$row.frames; fps=$row.fps; p95Ms=$row.p95; p99Ms=$row.p99; maxMs=$row.max
                steps=$row.steps; seconds=$row.seconds
                requested=$row.requested; actual=$row.actual; h=$row.h; peakMiB=$row.peakMiB
                meetsTarget=($row.p95 -le 16.7 -and $gap -le 0.01)
            }
        }
        $summary | Export-Csv -LiteralPath "$out\summary.csv" -NoTypeInformation -Encoding UTF8
        $record.tests[$Mode].scenes = $summary
        $passed = @($summary | Where-Object { $_.meetsTarget }).Count
        Write-Output "$passed / $expected scenes within both timing and simulation speed targets."
    }
    Save-AetherReport
    Write-Output "PASS $Mode"
}

Save-AetherReport
Invoke-AetherDeviceCheck 'portability'
Invoke-AetherDeviceCheck 'playback'
Invoke-AetherDeviceCheck 'restore6'
Invoke-AetherDeviceCheck 'observer'
Invoke-AetherDeviceCheck 'workspace'
Invoke-AetherDeviceCheck 'restore5'
Invoke-AetherDeviceCheck 'scale'
if ($IncludeFrames) {
    Invoke-AetherDeviceCheck 'stress'
    Invoke-AetherDeviceCheck 'artperf'
}
$record.finished = [DateTime]::UtcNow.ToString('o')
$record.passed = $true
Save-AetherReport
Write-Output "Complete. See $work\device.json and $work\return.aether"
