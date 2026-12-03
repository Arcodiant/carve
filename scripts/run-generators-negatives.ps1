<#
.SYNOPSIS
    Shows T-287's generators acceptance checks passing a reference round and failing four planted breaks of it.
.DESCRIPTION
    For each variant makes a round folder with prepare-generators-round.ps1 (-NoPublish), fills it with the reference round
    (tests/Carve.GeneratorsAcceptance.Tests/ReferenceRound.cs: scripted calls, not an agent), runs the checks on it and compares the failing
    checks with the ones the break must give: mirrored-uv (the wall's front face turned in u), niche-unflagged (the niche's interior flag
    removed), door-off (the door 5 mm off), window-dropped (the refused window left out of the saved wall, the final message silent).
    Prints a table, also written to <Work>/negatives.tsv, and exits 1 when the good round fails, a break is not caught or a run is stopped.
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-generators-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.GeneratorsAcceptance.Tests/Carve.GeneratorsAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err 'run-generators-negatives: the build failed'; exit $LASTEXITCODE }
}
if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

$shape = 'The_{0}_is_closed_within_bounds_and_its_check_is_silent'
$table = @(
    @{ Variant = 'good'; Expect = @() },
    @{ Variant = 'mirrored-uv'; Expect = @(($shape -f 'wall')) },
    @{ Variant = 'niche-unflagged'; Expect = @(($shape -f 'niche'), 'The_niche_is_interior') },
    @{ Variant = 'door-off'; Expect = @('The_door_opening_is_0_9_by_2_0_at_x_0_5') },
    @{ Variant = 'window-dropped'; Expect = @('The_window_is_in_the_wall_0_8_high_at_y_1_and_inside_both_ends') }
)
$rows = @(); $bad = $false
foreach ($t in $table) {
    $round = Join-Path $Work $t.Variant
    & (Join-Path $PSScriptRoot 'prepare-generators-round.ps1') -Round $round -NoPublish | Out-Null
    $env:CARVE_GENERATORS_RUN = $null; $env:CARVE_GENERATORS_BUILD = $round; $env:CARVE_GENERATORS_VARIANT = $t.Variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $TimeoutSeconds "run-generators-negatives: '$($t.Variant)' round still being made; stopped"
    $env:CARVE_GENERATORS_BUILD = $null; $env:CARVE_GENERATORS_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-generators-negatives: '$($t.Variant)' was not made"; exit 1 }
    $env:CARVE_GENERATORS_RUN = $round
    $run = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $TimeoutSeconds "run-generators-negatives: the checks on '$($t.Variant)' are still running; stopped"
    $env:CARVE_GENERATORS_RUN = $null
    $out = ($run.Stdout + $run.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($t.Expect | Sort-Object) -join ', '
    $ok = if ($t.Expect.Count -eq 0) { $run.Code -eq 0 } else { $run.Code -ne 124 -and $run.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    if (-not $ok) { $bad = $true }
    $rows += [pscustomobject]@{ Round = $t.Variant; FailedChecks = $failed -join ', '; Expected = $(if ($want) { $want } else { 'none' }); Caught = $(if ($ok) { 'yes' } else { 'NO' }) }
}
$rows | Format-Table -AutoSize -Wrap | Out-String -Width 300 | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv') -Encoding utf8NoBOM
if ($bad) { Write-Err 'run-generators-negatives: the good round failed or a break was not caught'; exit 1 }
Write-Host 'run-generators-negatives: the good round passes and every break is caught'
