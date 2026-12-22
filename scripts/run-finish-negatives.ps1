<#
.SYNOPSIS
    Shows T-318's finishing acceptance checks passing a reference round and failing eleven planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-finish-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.FinishAcceptance.Tests/ReferenceRound.cs: scripted calls, not an agent), runs the checks on it and compares the failing
    checks with the ones the break must give: thin-walls (0.025 thick: the inner rounds move too, so the rounds check fails with it), chamfered (1 segment, not rounded), soft-rims (the 12 edges not marked
    hard, so the walls bend), two-segments (2, not 3), over-budget (8 segments: fails the rounds check as well, as 3 segments cannot reach 400 triangles cleanly), other-server (a second MCP server in the init event), path-outside (a file path
    outside the folder), flat (not shaded smooth), old-glb (exported before the bevel), bent-rim (the rim top tilted 10.4 degrees: its outer round's top segment is bent too, so the rounds check fails with it)
    and unrecovered (the inward start solidified at the default offset, 0.66 x 0.38 x 0.46). Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the good round fails, a break is not caught
    or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-finish-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.FinishAcceptance.Tests/Carve.FinishAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-finish-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$session = 'The_session_ran_the_pinned_model_with_carve_alone_and_every_file_path_is_in_the_folder'
$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'thin-walls'; Expect = @('Every_wall_is_0_030_thick_within_1_mm_face_to_face', 'The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each') },
    @{ Variant = 'chamfered'; Expect = @('The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each') },
    @{ Variant = 'soft-rims'; Expect = @('The_exported_glb_loads_with_no_warning_and_each_large_flat_face_keeps_its_normal_within_1_degree') },
    @{ Variant = 'two-segments'; Expect = @('The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each') },
    @{ Variant = 'over-budget'; Expect = @('The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each', 'The_export_is_under_400_triangles') },
    @{ Variant = 'other-server'; Expect = @($session) },
    @{ Variant = 'path-outside'; Expect = @($session) },
    @{ Variant = 'flat'; Expect = @('The_exported_glb_loads_with_no_warning_and_each_large_flat_face_keeps_its_normal_within_1_degree') },
    @{ Variant = 'old-glb'; Expect = @('The_exported_glb_loads_with_no_warning_and_each_large_flat_face_keeps_its_normal_within_1_degree') },
    @{ Variant = 'bent-rim'; Expect = @('The_exported_glb_loads_with_no_warning_and_each_large_flat_face_keeps_its_normal_within_1_degree', 'The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each') },
    @{ Variant = 'unrecovered'; Expect = @('The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each', 'The_planter_is_closed_within_its_outside_size_and_its_check_is_silent') }
)
$rows = @(); $bad = $false
foreach ($t in $table) {
    $round = Join-Path $Work $t.Variant
    & (Join-Path $PSScriptRoot 'prepare-finish-round.ps1') -Round $round -NoPublish | Out-Null
    $env:CARVE_FINISH_ACCEPTANCE_RUN = $null; $env:CARVE_FINISH_ACCEPTANCE_BUILD = $round; $env:CARVE_FINISH_ACCEPTANCE_VARIANT = $t.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-finish-negatives: '$($t.Variant)' round still being made; stopped"
    $env:CARVE_FINISH_ACCEPTANCE_BUILD = $null; $env:CARVE_FINISH_ACCEPTANCE_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-finish-negatives: '$($t.Variant)' was not made"; exit 1 }
    $env:CARVE_FINISH_ACCEPTANCE_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $TimeoutSeconds "run-finish-negatives: the checks on '$($t.Variant)' are still running; stopped"
    $env:CARVE_FINISH_ACCEPTANCE_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($t.Expect | Sort-Object) -join ', '
    $ok = if ($t.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    if (-not $ok) { $bad = $true }
    $rows += [pscustomobject]@{ Round = $t.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-finish-negatives: the good round failed or a break was not caught'; exit 1 }
Write-Host 'run-finish-negatives: the good round passes and every break is caught'
