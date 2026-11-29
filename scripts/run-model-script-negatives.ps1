<#
.SYNOPSIS
    Shows T-249's fence acceptance checks passing a reference round and failing six planted breaks of it.
.DESCRIPTION
    Makes a round folder with prepare-script-round.ps1 (-NoPublish), fills it with the reference round (tests/Carve.ModelScriptAcceptance.Tests'
    scripted calls, not an agent: the script, a session that meets the post_3 refusal and mends start.carve, fence.carve and fence-7.carve, a
    transcript), runs the checks on it (they must pass), then breaks a copy six ways and runs them on each: the script edited for brief 2, the
    gate changed, post_3 left, a post off by 2 mm, the params missing from the record, a path outside the folder. Prints a table, also written
    to <Round>/acceptance/negatives.tsv with a Caught column, and exits 1 when the reference fails, a break passes or a run is stopped.
    Builds the checks first unless -NoBuild; each run is stopped after -ChecksTimeoutSeconds (exit 124, not caught).
#>
[CmdletBinding()]
param(
    [string]$Round = (Join-Path ([IO.Path]::GetTempPath()) 'carve-model-script-reference/round'),
    [string]$Configuration = 'Debug',
    [switch]$NoBuild,
    [int]$ChecksTimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'bounded-run.ps1')
$tests = Join-Path $root 'tests/Carve.ModelScriptAcceptance.Tests/Carve.ModelScriptAcceptance.Tests.csproj'
if (-not $NoBuild) {
    dotnet build $tests -c $Configuration --nologo -v q 2>&1 | ForEach-Object { Write-Err $_ }
    if ($LASTEXITCODE -ne 0) { Write-Err "run-model-script-negatives: the build failed"; exit $LASTEXITCODE }
}

if (Test-Path $Round) { Remove-Item $Round -Recurse -Force }
& (Join-Path $PSScriptRoot 'prepare-script-round.ps1') -Round $Round -NoPublish | Out-Null
$Round = (Resolve-Path $Round).Path.TrimEnd([char[]]@([char]92, '/'))
$env:CARVE_MODEL_SCRIPT_RUN = $null
$env:CARVE_MODEL_SCRIPT_BUILD = $Round
$made = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo', '--filter', 'FullyQualifiedName~Build_the_reference_round') $root $ChecksTimeoutSeconds `
    "run-model-script-negatives: the reference round is still being made after $ChecksTimeoutSeconds s; stopped"
$env:CARVE_MODEL_SCRIPT_BUILD = $null
if ($made.Code -ne 0) { Write-Err (($made.Stdout + $made.Stderr) -join "`n"); Write-Err "run-model-script-negatives: the reference round was not made"; exit 1 }

$work = Join-Path ([IO.Path]::GetTempPath()) 'carve-model-script-negatives'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null

function New-Copy([string]$name) {
    # each copy keeps the round's folder name, which the path check ties the session's folder to
    $d = Join-Path (Join-Path $work $name) (Split-Path $Round -Leaf)
    New-Item -ItemType Directory (Split-Path $d -Parent) | Out-Null
    Copy-Item $Round $d -Recurse
    return $d
}

function Edit-Carve([string]$dir, [string]$file, [scriptblock]$edit) {
    $d = Get-Content (Join-Path $dir $file) -Raw | ConvertFrom-Json
    & $edit $d
    $d | ConvertTo-Json -Depth 50 -Compress | Set-Content (Join-Path $dir $file) -Encoding utf8NoBOM
}

function Add-ToolUse([string]$dir, [string]$name, [string]$path) {
    $line = @{ type = 'assistant'; message = @{ content = @(@{ type = 'tool_use'; id = 'tx'; name = $name; input = @{ file_path = $path } }) } } | ConvertTo-Json -Depth 8 -Compress
    Add-Content (Join-Path $dir 'transcript.jsonl') $line -Encoding utf8NoBOM
}

$rows = @()
function Run-Checks([string]$name, [string]$dir, [bool]$expectPass = $false) {
    $env:CARVE_MODEL_SCRIPT_RUN = $dir
    $checks = Invoke-BoundedDotnet @('test', $tests, '-c', $Configuration, '--no-build', '--nologo') $root $ChecksTimeoutSeconds `
        "run-model-script-negatives: the checks on '$name' are still running after $ChecksTimeoutSeconds s; stopped"
    $out = ($checks.Stdout + $checks.Stderr) -join "`n"
    $failed = @([regex]::Matches($out, '(?m)^\s+Failed (\S+)') | ForEach-Object { $_.Groups[1].Value -replace '^.*\.', '' })
    $ok = if ($expectPass) { $checks.Code -eq 0 } else { $checks.Code -ne 124 -and $checks.Code -ne 0 -and $failed.Count -gt 0 }
    $script:rows += [pscustomobject]@{
        Broken = $name
        FailedChecks = $(if ($checks.Code -eq 124) { 'stopped (time limit)' } else { $failed -join ', ' })
        Caught = $(if ($ok) { 'yes' } else { 'NO' })
    }
}

Run-Checks 'none (the reference round must pass)' $Round $true

# 1. the script edited for brief 2: its defaults changed to 7 and 2.4 and an Edit of it after the first save
$d = New-Copy 'edited'
$f = Join-Path $d 'fence.carvescript'
(Get-Content $f -Raw).Replace('param n = 5', 'param n = 7').Replace('param s = 1.8', 'param s = 2.4') | Set-Content $f -NoNewline -Encoding utf8NoBOM
Add-ToolUse $d 'Edit' (Join-Path $Round 'fence.carvescript')
Run-Checks 'script edited for brief 2' $d

# 2. the gate changed (a vertex 1 cm up) in fence-7.carve
$d = New-Copy 'gate'
Edit-Carve $d 'fence-7.carve' { param($m) ($m.meshes | Where-Object name -eq 'gate').vertices[0][1] = 0.01 }
Run-Checks 'gate changed' $d

# 3. post_3 left: fence.carve holds the start file's hand-made post_3, and the record does not list it
$d = New-Copy 'post3'
$old = (Get-Content (Join-Path $root 'scripts/script-round/start.carve') -Raw | ConvertFrom-Json).meshes | Where-Object name -eq 'post_3'
Edit-Carve $d 'fence.carve' { param($m)
    $m.meshes = @($m.meshes | ForEach-Object { if ($_.name -eq 'post_3') { $old } else { $_ } })
    $m.generated[0].meshes = @($m.generated[0].meshes | Where-Object name -ne 'post_3') }
Run-Checks 'post_3 left (hand-made, not in the record)' $d

# 4. a post off by 2 mm along x
$d = New-Copy 'off'
Edit-Carve $d 'fence.carve' { param($m) foreach ($v in ($m.meshes | Where-Object name -eq 'post_2').vertices) { $v[0] += 0.002 } }
Run-Checks 'post_2 off by 2 mm' $d

# 5. the params missing from the record of fence-7.carve
$d = New-Copy 'params'
Edit-Carve $d 'fence-7.carve' { param($m) $m.generated[0].params = [pscustomobject]@{} }
Run-Checks 'params missing from the record' $d

# 6. a file-tool path outside the folder
$d = New-Copy 'outside'
Add-ToolUse $d 'Write' (Join-Path (Split-Path $Round -Parent) 'elsewhere.txt')
Run-Checks 'a path outside the folder' $d

$rows | Format-Table -AutoSize | Out-String | Write-Host
New-Item -ItemType Directory -Force (Join-Path $Round 'acceptance') | Out-Null
$rows | ConvertTo-Csv -Delimiter "`t" -NoTypeInformation | Set-Content (Join-Path $Round 'acceptance/negatives.tsv')
$missed = @($rows | Where-Object { $_.Caught -ne 'yes' })
if ($missed.Count -gt 0) {
    Write-Err "run-model-script-negatives: not as expected: $(($missed | ForEach-Object Broken) -join '; ')"
    exit 1
}
exit 0
