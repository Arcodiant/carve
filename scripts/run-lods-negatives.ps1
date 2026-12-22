<#
.SYNOPSIS
    Shows T-333's LODs acceptance checks passing a reference round and failing eight planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-lods-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.LodsAcceptance.Tests/ReferenceRound.cs: scripted calls, not an agent), runs the checks on it and compares the failing
    checks with the ones the break must give: lod-over-budget (LOD1 at level 1, 604 triangles), lods-out-of-order (LOD2 the same as LOD1),
    no-collision, non-convex-collision (level 0 kept), chain-missing (the .glb exported before any LOD), path-outside (a save beside the folder),
    other-server (a second MCP server in the init event), other-warning (a face deleted: a check warning that is neither collision nor budget). Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the good
    round fails, a break is not caught by exactly its named checks or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-lods-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.LodsAcceptance.Tests/Carve.LodsAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-lods-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$t = @{
    Budget = 'Each_lod_is_within_its_budget'; Order = 'Each_lod_after_0_draws_fewer_triangles_than_the_one_before'
    Collision = 'A_collision_level_is_set_and_check_has_no_collision_warning'; Glb = 'The_glb_loads_with_split_parts_and_the_engine_groups_each_kept_node_with_its_levels'
    CollisionFile = 'The_collision_file_s_nodes_are_the_collision_parts'; Paths = 'Every_file_tool_path_is_under_the_session_folder'
    Init = 'The_init_event_names_the_pinned_model_and_carve_alone'; Other = 'Check_has_no_warning_beyond_the_collision_and_budget_ones'
}
$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'lod-over-budget'; Expect = @($t.Budget) },
    @{ Variant = 'lods-out-of-order'; Expect = @($t.Order) },
    @{ Variant = 'no-collision'; Expect = @($t.Collision, $t.CollisionFile) },
    @{ Variant = 'non-convex-collision'; Expect = @($t.Collision) },
    @{ Variant = 'chain-missing'; Expect = @($t.Glb) },
    @{ Variant = 'path-outside'; Expect = @($t.Paths) },
    @{ Variant = 'other-server'; Expect = @($t.Init) },
    @{ Variant = 'other-warning'; Expect = @($t.Other) }
)
$rows = @(); $bad = $false
foreach ($v in $table) {
    $round = Join-Path $Work $v.Variant
    & (Join-Path $PSScriptRoot 'prepare-lods-round.ps1') -Round $round -NoPublish | Out-Null
    $env:CARVE_LODS_ACCEPTANCE_RUN = $null; $env:CARVE_LODS_BUILD = $round; $env:CARVE_LODS_VARIANT = $v.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-lods-negatives: '$($v.Variant)' round still being made; stopped"
    $env:CARVE_LODS_BUILD = $null; $env:CARVE_LODS_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-lods-negatives: '$($v.Variant)' was not made"; exit 1 }
    $env:CARVE_LODS_ACCEPTANCE_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $TimeoutSeconds "run-lods-negatives: the checks on '$($v.Variant)' are still running; stopped"
    $env:CARVE_LODS_ACCEPTANCE_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($v.Expect | Sort-Object) -join ', '
    $ok = if ($v.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    if (-not $ok) { $bad = $true }
    $rows += [pscustomobject]@{ Round = $v.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-lods-negatives: the good round failed or a break was not caught'; exit 1 }
Write-Host 'run-lods-negatives: the good round passes and every break is caught'
