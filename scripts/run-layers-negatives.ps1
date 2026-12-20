<#
.SYNOPSIS
    Shows T-271's layered-materials acceptance checks passing a reference round and failing five planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-layers-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.LayersAcceptance.Tests/ReferenceRound.cs: scripted calls through carve's tools, not an agent), runs the checks on it and compares
    the failing checks with the ones the break must give: dirt-in-base (the dirt a base-colour graph reading occlusion, no layer for it),
    redefined (brief 2 makes the whole material again: both layers deleted, define_material with the base's roughness left out, both layers added
    back with the new paint colour), dirt-moved (brief 2 also widens the dirt's occlusion reach), grip-painted (the grip given the steel material
    and the paint's faces), file-tool (a Bash call in the transcript). Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the
    good round fails, a break is not caught as expected or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-layers-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 900
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.LayersAcceptance.Tests/Carve.LayersAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-layers-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'dirt-in-base'; Expect = @('The_steel_material_has_a_faces_or_group_layer_and_an_occlusion_layer') },
    @{ Variant = 'redefined'; Expect = @('Between_the_files_only_the_paint_layers_colour_changed', 'Texels_outside_the_paint_mask_are_byte_equal_between_the_files') },
    @{ Variant = 'dirt-moved'; Expect = @('Between_the_files_only_the_paint_layers_colour_changed', 'Texels_outside_the_paint_mask_are_byte_equal_between_the_files') },
    @{ Variant = 'grip-painted'; Expect = @('The_grips_texels_match_the_starting_files') },
    @{ Variant = 'file-tool'; Expect = @('Two_briefs_ran_in_one_session_on_the_pinned_model_calling_only_carve_and_patina') }
)
$rows = @(); $bad = $false
foreach ($t in $table) {
    $round = Join-Path $Work $t.Variant
    & (Join-Path $PSScriptRoot 'prepare-layers-round.ps1') -Round $round -NoPublish | Out-Null
    # dirt-in-base's base-colour graph: T-168's reference steel graph, which reads occlusion
    Copy-Item (Join-Path $PSScriptRoot 'weathering-round/reference-steel.texgraph') (Join-Path $round 'dirt-base.texgraph')
    $env:CARVE_LAYERS_RUN = $null; $env:CARVE_LAYERS_BUILD = $round; $env:CARVE_LAYERS_VARIANT = $t.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-layers-negatives: '$($t.Variant)' round still being made; stopped"
    $env:CARVE_LAYERS_BUILD = $null; $env:CARVE_LAYERS_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-layers-negatives: '$($t.Variant)' was not made"; exit 1 }
    $env:CARVE_LAYERS_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~LayersAcceptanceTests') $root $TimeoutSeconds "run-layers-negatives: the checks on '$($t.Variant)' are still running; stopped"
    $env:CARVE_LAYERS_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' } | Sort-Object -Unique)
    $want = ($t.Expect | Sort-Object) -join ', '
    $ok = if ($t.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and ($failed -join ', ') -eq $want }
    if (-not $ok) { $bad = $true; ($out -split "`n" | Select-String 'Error Message|Assert' -Context 0, 2 | Select-Object -First 6) | Out-Host }
    $rows += [pscustomobject]@{ Round = $t.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-layers-negatives: the good round failed or a break was not caught as expected'; exit 1 }
Write-Host 'run-layers-negatives: the good round passes and every break is caught'
