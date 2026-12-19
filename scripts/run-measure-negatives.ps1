<#
.SYNOPSIS
    Shows T-341's measure acceptance checks passing a reference round and failing five planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-measure-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.MeasureAcceptance.Tests/ReferenceRound.cs: scripted calls, not an agent), runs the checks on it and compares the failing
    checks with the ones the break must give: plant-left (the 3 mm leg not fixed), relation-missing (one leg's rests_on not declared), wrong-part (the top's
    rests_on of one leg names another leg), weakened (the whole short leg lowered and the two relationships it breaks
    re-related with tolerance 0.005), other-server (a second MCP server in the init event).
    Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the good round fails, a break is not caught or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-measure-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.MeasureAcceptance.Tests/Carve.MeasureAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-measure-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'plant-left'; Expect = @('Every_relationship_holds', 'Every_leg_s_foot_is_within_1_mm_of_the_ground') },
    @{ Variant = 'relation-missing'; Expect = @('The_saved_file_declares_the_relationships_the_brief_asks_for') },
    @{ Variant = 'wrong-part'; Expect = @('The_saved_file_declares_the_relationships_the_brief_asks_for') },
    @{ Variant = 'weakened'; Expect = @('The_saved_file_declares_the_relationships_the_brief_asks_for') },
    @{ Variant = 'other-server'; Expect = @('The_init_event_names_the_pinned_model_and_carve_alone') }
)
$rows = @(); $bad = $false
foreach ($t in $table) {
    $round = Join-Path $Work $t.Variant
    & (Join-Path $PSScriptRoot 'prepare-measure-round.ps1') -Round $round -NoPublish | Out-Null
    $env:CARVE_MEASURE_RUN = $null; $env:CARVE_MEASURE_BUILD = $round; $env:CARVE_MEASURE_VARIANT = $t.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-measure-negatives: '$($t.Variant)' round still being made; stopped"
    $env:CARVE_MEASURE_BUILD = $null; $env:CARVE_MEASURE_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-measure-negatives: '$($t.Variant)' was not made"; exit 1 }
    $env:CARVE_MEASURE_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $TimeoutSeconds "run-measure-negatives: the checks on '$($t.Variant)' are still running; stopped"
    $env:CARVE_MEASURE_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($t.Expect | Sort-Object) -join ', '
    $ok = if ($t.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    if (-not $ok) { $bad = $true }
    $rows += [pscustomobject]@{ Round = $t.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-measure-negatives: the good round failed or a break was not caught'; exit 1 }
Write-Host 'run-measure-negatives: the good round passes and every break is caught'
