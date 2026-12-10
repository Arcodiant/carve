<#
.SYNOPSIS
    Shows T-296's part-functions acceptance checks passing a reference round and failing planted breaks of it.
.DESCRIPTION
    Makes a round folder with prepare-parts-round.ps1 (-NoPublish) for each variant and fills it with the reference round (tests/Carve.PartsFunctionsAcceptance.Tests'
    scripted calls, not an agent: the script as a first try would have it, the refusal of a negative scale, the Edit that mends it, room.carve and room.glb, then
    brief 2's Edit of the beam function, a reopen and rerun, room-2.carve and room-2.glb). The checks run on the good round (it must pass, also given with / separators)
    and on each break: a beam not instanced, a beam missed by brief 2, the shutters not mirrored, the shutters symmetric, brief 2 made by editing each beam's placement, the scene export in
    the default mode, the right shutter by a negative scale in the file, the script rewritten by Write after the first save, a path outside the folder, another MCP
    server called, another model. A break is caught only when exactly the checks it names fail. Prints a table, also written to <Work>/negatives.tsv with a Caught
    column, and exits 1 when a passing round fails, a break is not caught or a run is stopped.
    Builds the checks first unless -NoBuild; each run is stopped after -ChecksTimeoutSeconds (exit 124, not caught).
#>
[CmdletBinding()]
param(
    [string]$Work = (Join-Path ([IO.Path]::GetTempPath()) 'carve-parts-functions-negatives'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$ChecksTimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.PartsFunctionsAcceptance.Tests/Carve.PartsFunctionsAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err "run-parts-functions-negatives: the build failed"; exit $LASTEXITCODE }
}

if (Test-Path $Work) { Remove-Item $Work -Recurse -Force }
New-Item -ItemType Directory $Work | Out-Null

# A round folder of one variant of the reference round; each keeps the folder name 'round', which the path check ties the session's folder to.
function New-Round([string]$variant) {
    $d = Join-Path (Join-Path $Work $variant) 'round'
    & (Join-Path $PSScriptRoot 'prepare-parts-round.ps1') -Round $d -NoPublish | Out-Null
    $d = (Resolve-Path $d).Path.TrimEnd([char[]]@([char]92, '/'))
    $env:CARVE_PARTS_FUNCTIONS_RUN = $null
    $env:CARVE_PARTS_FUNCTIONS_BUILD = $d
    $env:CARVE_PARTS_FUNCTIONS_VARIANT = $variant
    $made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $ChecksTimeoutSeconds `
        "run-parts-functions-negatives: the round '$variant' is still being made after $ChecksTimeoutSeconds s; stopped"
    $env:CARVE_PARTS_FUNCTIONS_BUILD = $null
    $env:CARVE_PARTS_FUNCTIONS_VARIANT = $null
    if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-parts-functions-negatives: the round '$variant' was not made"; exit 1 }
    return $d
}

function New-Copy([string]$round, [string]$name) {
    $d = Join-Path (Join-Path $Work $name) 'round'
    New-Item -ItemType Directory (Split-Path $d -Parent) | Out-Null
    Copy-Item $round $d -Recurse
    return $d
}

function Add-ToolUse([string]$dir, [string]$name, [hashtable]$inputs) {
    $line = @{ type = 'assistant'; message = @{ content = @(@{ type = 'tool_use'; id = 'tx'; name = $name; input = $inputs }) } } | ConvertTo-Json -Depth 8 -Compress
    Add-Content (Join-Path $dir 'transcript.jsonl') $line -Encoding utf8NoBOM
}

# The checks by name, for the failures each break must give exactly.
$measure = 'Both_files_hold_the_briefs_parts_and_nothing_else_each_within_1_mm_of_its_bounds'
$instances = 'The_beams_are_instances_of_one_owner_in_both_files'
$mirror = 'The_shutters_are_mirror_images_in_world_space_with_no_negative_scale'
$replay = 'Each_file_is_what_its_script_gives_from_clear_by_content'
$between = 'Between_the_two_files_every_beams_depth_grew_by_50_mm_with_its_top_in_place_and_nothing_else_changed'
$oneFn = 'Brief_2_edited_one_function_and_no_placement'
$glb = 'The_scene_glb_has_every_part_as_a_node_and_the_beams_share_one_mesh'
$paths = 'Every_file_tool_path_is_under_the_sessions_folder'
$conditions = 'The_round_ran_on_its_pinned_model_with_carve_its_only_MCP_server'

$rows = @()
function Run-Checks([string]$name, [string]$dir, [string[]]$expect = @()) {
    $env:CARVE_PARTS_FUNCTIONS_RUN = $dir
    $checks = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $ChecksTimeoutSeconds `
        "run-parts-functions-negatives: the checks on '$name' are still running after $ChecksTimeoutSeconds s; stopped"
    $env:CARVE_PARTS_FUNCTIONS_RUN = $null
    $out = ($checks.Stdout + $checks.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $want = ($expect | Sort-Object) -join ', '
    $ok = if ($expect.Count -eq 0) { $checks.Code -eq 0 } else { $checks.Code -ne 124 -and $checks.Code -ne 0 -and (($failed | Sort-Object) -join ', ') -eq $want }
    $script:rows += [pscustomobject]@{
        Broken = $name
        FailedChecks = $(if ($checks.Code -eq 124) { 'stopped (time limit)' } else { $failed -join ', ' })
        Expected = $(if ($expect.Count -eq 0) { 'none' } else { $want })
        Caught = $(if ($ok) { 'yes' } else { 'NO' })
    }
}

$good = New-Round 'good'
Run-Checks 'none (the reference round must pass)' $good
Run-Checks 'none (the round given with / separators must pass)' $good.Replace([string][char]92, '/')

# a Read of the script after the saves is no change of it
$d = New-Copy $good 'late-read'
Add-ToolUse $d 'Read' @{ file_path = (Join-Path $good 'room.carvescript') }
Run-Checks 'none (a Read of the script after the saves must pass)' $d

Run-Checks 'a beam not instanced (each beam its own call)' (New-Round 'beam-not-instanced') @($instances, $glb)
Run-Checks 'a beam missed by brief 2 (beam_3 from a copy of the function)' (New-Round 'beam-missed') @($measure, $instances, $between, $glb)
Run-Checks 'the shutters not mirrored (the same shape twice)' (New-Round 'shutters-copied') @($mirror)
Run-Checks 'the shutters symmetric (a latch on both edges, so a translated copy mirrors)' (New-Round 'shutters-symmetric') @($mirror)
Run-Checks 'brief 2 by editing each beam placement (scale 1.2)' (New-Round 'brief-2-by-placement') @($oneFn)
Run-Checks 'room-2.glb exported in the default mode' (New-Round 'export-default') @($glb)

# the right shutter turned into a negative scale in both files (the refused way, as a file edit): the reader refuses such a file, so every check that loads one fails
$d = New-Copy $good 'negative-scale'
foreach ($f in 'room.carve', 'room-2.carve') {
    $text = Get-Content (Join-Path $d $f) -Raw
    $text.Replace('"name": "shutter_right", "parent": null, "translation": [4.7, 1.6, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1]', '"name": "shutter_right", "parent": null, "translation": [4.7, 1.6, 0], "rotation": [0, 0, 0, 1], "scale": [-1, 1, 1]') |
        Set-Content (Join-Path $d $f) -NoNewline -Encoding utf8NoBOM
}
Run-Checks 'the right shutter by a negative scale in the files' $d @($measure, $instances, $mirror, $replay, $between)

# the script rewritten with Write after the first save
$d = New-Copy $good 'rewritten'
Add-ToolUse $d 'Write' @{ file_path = (Join-Path $good 'room.carvescript') }
Run-Checks 'script rewritten by Write after the first save' $d @($replay, $oneFn)

$d = New-Copy $good 'outside'
Add-ToolUse $d 'Write' @{ file_path = (Join-Path (Split-Path $d -Parent) 'elsewhere.txt') }
Run-Checks 'a path outside the folder' $d @($paths)

$d = New-Copy $good 'server'
Add-ToolUse $d 'mcp__blender__get_scene_info' @{}
Run-Checks 'another MCP server called' $d @($conditions)

$d = New-Copy $good 'model'
$t = Join-Path $d 'transcript.jsonl'
((Get-Content $t -Raw) -replace '"model":"[^"]*"', '"model":"claude-other"') | Set-Content $t -NoNewline -Encoding utf8NoBOM
Run-Checks 'another model' $d @($conditions)

$rows | Format-Table -AutoSize | Out-String | Write-Host
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Work 'negatives.tsv')
$missed = @($rows | Where-Object { $_.Caught -ne 'yes' })
if ($missed.Count -gt 0) {
    Write-Err "run-parts-functions-negatives: not as expected: $(($missed | ForEach-Object Broken) -join '; ')"
    exit 1
}
exit 0
