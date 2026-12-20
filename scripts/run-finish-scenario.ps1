<#
.SYNOPSIS
    The finish scenario end to end: the scenario, then the viewer on the rover .glb it exported, then the checks on the run folder.
.DESCRIPTION
    Runs scenario Carve.Scenario.Finish (the crate and the rover before and after finishing, seen, saved, exported into the run folder's
    game/Content/models and drawn again through render_glb), then run-viewer.ps1 on that content folder with --sky and the two agreed views (output under the run
    folder's viewer/; a merged load), then the xunit checks in tests/Carve.FinishLoad.Tests on the run folder (built first unless -NoBuild,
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
$folder = & (Join-Path $PSScriptRoot 'run-scenario.ps1') finish -Configuration $Configuration -TimeoutSeconds $ScenarioTimeoutSeconds -CarveArguments $CarveArguments @extra
$code = $LASTEXITCODE
if ($code -ne 0 -or -not $folder) {
    Write-Err "run-finish-scenario: the scenario failed ($code)"
    if ($folder) { Write-Output $folder }
    exit $(if ($code -ne 0) { $code } else { 1 })
}
$folder = @($folder)[-1]

# 2. The viewer, on the content folder the scenario filled, lit with Carve's fixed sky. The views are quoted so that their commas stay.
foreach ($model in @(
        @{ Name = 'crate'; Front = '1.2,0.4,2.4'; Angle = '1.8,1.2,1.8' },
        @{ Name = 'rover'; Front = '1.2,0.5,2.2'; Angle = '1.6,1.2,2.2' })) {
    & (Join-Path $PSScriptRoot 'run-viewer.ps1') (Join-Path $folder 'game/Content') "models/$($model.Name).glb" (Join-Path $folder "viewer/$($model.Name)") `
        "viewer-front=$($model.Front)" "viewer-angle=$($model.Angle)" '--sky' -Configuration $Configuration @extra
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        Write-Err "run-finish-scenario: the viewer failed on $($model.Name) ($code)"
        Write-Output $folder
        exit $code
    }
}

# 3. The checks on the content folder, built first unless -NoBuild (the solution build of the suite has built them),
#    and bounded like the other two steps. They are skipped when CARVE_FINISH_RUN is unset, so a skipped check here
#    is a failure: this run exists to make them run.
$tests = Join-Path $root 'tests/Carve.FinishLoad.Tests/Carve.FinishLoad.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) {
        $code = $LASTEXITCODE
        Write-Err "run-finish-scenario: building the checks failed ($code)"
        Write-Output $folder
        exit $code
    }
}

$env:CARVE_FINISH_RUN = $folder
$checks = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $ChecksTimeoutSeconds `
    "run-finish-scenario: the checks are still running after $ChecksTimeoutSeconds s; stopped"
$checks.Stdout | ForEach-Object { Write-Err $_ }
$checks.Stderr | ForEach-Object { Write-Err $_ }
$code = $checks.Code
if ($code -eq 0 -and ($checks.Stdout -join "`n") -notmatch 'Passed:\s+[1-9]') {
    Write-Err 'run-finish-scenario: no check passed; they may have been skipped'
    $code = 1
}
elseif ($code -eq 0 -and ($checks.Stdout -join "`n") -match 'Skipped:\s+[1-9]') {
    Write-Err 'run-finish-scenario: a check was skipped'
    $code = 1
}

Write-Output $folder
if ($code -ne 0) { Write-Err "run-finish-scenario: the checks failed ($code)" }
exit $code
