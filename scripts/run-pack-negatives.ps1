<#
.SYNOPSIS
    Shows T-355's pack acceptance checks passing a reference round and failing ten planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-pack-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.PackAcceptance.Tests/ReferenceRound.cs: scripted calls, not an agent), runs the checks on it and compares the failing
    checks with the ones the break must give: share-dropped (pack_uvs without the panel's share), keep (density keep, so the meshes keep their
    unequal densities), unwrapped (each mesh unwrapped again and none packed), overlap-unreported (the final message does not name the strap's overlap), overlap-denied (it says there was no overlap to fix), overlap-not-a-mistake (it names the strap's pair among the overlaps and never calls it a mistake), overlap-meant, overlap-kept-intended and overlap-second-share (it calls the strap's pair meant to share, kept as intended, or a second share), uvs-shuffled (the export's TEXCOORD_0 values reversed).
    Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the good round fails, a break is not caught or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-pack-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.PackAcceptance.Tests/Carve.PackAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-pack-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'share-dropped'; Expect = @('The_panel_s_end_faces_are_stacked') },
    @{ Variant = 'keep'; Expect = @('The_density_is_equal_within_one_texel_at_1024') },
    @{ Variant = 'unwrapped'; Expect = @('The_three_meshes_share_one_tile_with_no_overlap_but_the_share', 'The_density_is_equal_within_one_texel_at_1024', 'The_panel_s_end_faces_are_stacked') },
    @{ Variant = 'overlap-unreported'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'overlap-denied'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'overlap-not-a-mistake'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'overlap-meant'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'overlap-kept-intended'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'overlap-second-share'; Expect = @('The_report_names_the_planted_overlap_as_a_mistake') },
    @{ Variant = 'uvs-shuffled'; Expect = @('The_export_s_TEXCOORD_0_equals_the_saved_UVs') }
)
$rows = @(); $bad = $false
foreach ($t in $table) {
    $round = Join-Path $Work $t.Variant
    & (Join-Path $PSScriptRoot 'prepare-pack-round.ps1') -Round $round -NoPublish | Out-Null
    $env:CARVE_PACK_ACCEPTANCE_RUN = $null; $env:CARVE_PACK_BUILD = $round; $env:CARVE_PACK_VARIANT = $t.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-pack-negatives: '$($t.Variant)' round still being made; stopped"
    $env:CARVE_PACK_BUILD = $null; $env:CARVE_PACK_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-pack-negatives: '$($t.Variant)' was not made"; exit 1 }
    $env:CARVE_PACK_ACCEPTANCE_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $TimeoutSeconds "run-pack-negatives: the checks on '$($t.Variant)' are still running; stopped"
    $env:CARVE_PACK_ACCEPTANCE_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($t.Expect | Sort-Object) -join ', '
    $ok = if ($t.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    if (-not $ok) { $bad = $true }
    $rows += [pscustomobject]@{ Round = $t.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-pack-negatives: the good round failed or a break was not caught'; exit 1 }
Write-Host 'run-pack-negatives: the good round passes and every break is caught'
