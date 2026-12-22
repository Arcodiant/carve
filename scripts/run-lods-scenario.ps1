<#
.SYNOPSIS
    The LODs scenario end to end: the scenario, then the viewer on the rover-lods .glb it exported at each LOD, then the checks on the run folder.
.DESCRIPTION
    Runs scenario Carve.Scenario.Lods (M-12's rover through the tools, seen at every LOD, saved, reopened and exported with its collision file
    into the run folder's game/Content/models, with four Scry scenes beside it), then run-viewer.ps1 on that content folder with --sky, the two agreed
    views and --lod 0, 1 and 2 (output under the run folder's viewer/lod<n>/; a LodGroups load), then the xunit checks in tests/Carve.LodsLoad.Tests on the run folder (built first unless -NoBuild,
    stopped after -ChecksTimeoutSeconds with exit 124). It fails if any step does, or a check is skipped.
    The run folder's path is the last thing on stdout; everything else goes to stderr.
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$ChecksTimeoutSeconds = 180,
    [int]$ScenarioTimeoutSeconds = 900,
    [string[]]$CarveArguments = @()
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

. (Join-Path $PSScriptRoot 'bounded-run.ps1')

$extra = @{}
if ($NoBuild) { $extra.NoBuild = $true }

# 1. The scenario.
$folder = & (Join-Path $PSScriptRoot 'run-scenario.ps1') lods -Configuration $Configuration -TimeoutSeconds $ScenarioTimeoutSeconds -CarveArguments $CarveArguments @extra
$code = $LASTEXITCODE
if ($code -ne 0 -or -not $folder) {
    Write-Err "run-lods-scenario: the scenario failed ($code)"
    if ($folder) { Write-Output $folder }
    exit $(if ($code -ne 0) { $code } else { 1 })
}
$folder = @($folder)[-1]

# 2. The viewer, on the content folder the scenario filled, lit with Carve's fixed sky. The views are quoted so that their commas stay.
foreach ($lod in 0, 1, 2) {
    & (Join-Path $PSScriptRoot 'run-viewer.ps1') (Join-Path $folder 'game/Content') 'models/rover-lods.glb' (Join-Path $folder "viewer/lod$lod") `
        'viewer-front=1.2,0.5,2.2' 'viewer-angle=1.6,1.2,2.2' '--sky' '--lod' "$lod" -Configuration $Configuration @extra
    $code = $LASTEXITCODE
    # The wheel's outline is read from a side view at 2048, where the sagitta of its 24-gon is two pixels: counted by the checks.
    if ($code -eq 0) {
        & (Join-Path $PSScriptRoot 'run-viewer.ps1') (Join-Path $folder 'game/Content') 'models/rover-lods.glb' (Join-Path $folder "viewer/lod${lod}-side") `
            'viewer-side=0,0,1' '--sky' '--lod' "$lod" '--Empyrean:Graphics:WindowWidth=2048' '--Empyrean:Graphics:WindowHeight=2048' -Configuration $Configuration @extra
        $code = $LASTEXITCODE
    }
    if ($code -ne 0) {
        Write-Err "run-lods-scenario: the viewer failed at --lod $lod ($code)"
        Write-Output $folder
        exit $code
    }
}

# 3. The checks on the content folder, built first unless -NoBuild (the solution build of the suite has built them),
#    and bounded like the other two steps. They are skipped when CARVE_LODS_RUN is unset, so a skipped check here
#    is a failure: this run exists to make them run.
$tests = Join-Path $root 'tests/Carve.LodsLoad.Tests/Carve.LodsLoad.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) {
        $code = $LASTEXITCODE
        Write-Err "run-lods-scenario: building the checks failed ($code)"
        Write-Output $folder
        exit $code
    }
}

$env:CARVE_LODS_RUN = $folder
$checks = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $ChecksTimeoutSeconds `
    "run-lods-scenario: the checks are still running after $ChecksTimeoutSeconds s; stopped"
$checks.Stdout | ForEach-Object { Write-Err $_ }
$checks.Stderr | ForEach-Object { Write-Err $_ }
$code = $checks.Code
if ($code -eq 0 -and ($checks.Stdout -join "`n") -notmatch 'Passed:\s+[1-9]') {
    Write-Err 'run-lods-scenario: no check passed; they may have been skipped'
    $code = 1
}
elseif ($code -eq 0 -and ($checks.Stdout -join "`n") -match 'Skipped:\s+[1-9]') {
    Write-Err 'run-lods-scenario: a check was skipped'
    $code = 1
}

Write-Output $folder
if ($code -ne 0) { Write-Err "run-lods-scenario: the checks failed ($code)" }
exit $code
