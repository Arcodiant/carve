<#
.SYNOPSIS
    T-271: makes the folder of one layered-materials acceptance round (M-30).
.DESCRIPTION
    -Round is the folder to make. It gets wrench.carve (samples/wrench.carve with a plain steel material on its steel group, version 6 as carve
    writes a model whose materials have no graph and no layer), breakup.texgraph (samples/graphs), prompt.txt and prompt-2.txt (the two briefs,
    scripts/layers-round), .mcp.json for carve and patina published (Release) from this worktree into -Servers (not the published copy in
    %LOCALAPPDATA%\carve-mcp) with the round folder as their working folder, and run-session.cmd: one headless session for brief 1 and the same
    session resumed for brief 2, model pinned to claude-opus-5-5 (the person's condition of 2026-12-01), both servers' tools allowed and no
    built-in tool (--tools ""). Nothing is planted. -NoPublish reuses the servers already in -Servers.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Round,
    [string]$Servers = (Join-Path $env:TEMP 'carve-m30-t271'),
    [switch]$NoPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$here = Join-Path $PSScriptRoot 'layers-round'
New-Item -ItemType Directory -Force $Round | Out-Null
$Round = (Resolve-Path $Round).Path

Copy-Item (Join-Path $root 'samples/graphs/breakup.texgraph') (Join-Path $Round 'breakup.texgraph') -Force
foreach ($f in 'prompt.txt', 'prompt-2.txt') { Copy-Item (Join-Path $here $f) (Join-Path $Round $f) -Force }

# The starting file: the wrench with UVs and a plain steel material on its steel group.
$d = Get-Content (Join-Path $root 'samples/wrench.carve') -Raw | ConvertFrom-Json -AsHashtable
$mesh = $d.meshes[0]
$d.carve = 6
$d.materials = @(@{ name = 'steel'; base_colour = '#A9ADB3'; metallic = 1; roughness = 0.35 })
$mesh.materials = @(@{ material = 'steel'; faces = @($mesh.groups | Where-Object { $_.name -eq 'steel' })[0].faces })
$d | ConvertTo-Json -Depth 50 -Compress | Set-Content (Join-Path $Round 'wrench.carve') -Encoding utf8NoBOM

if (-not $NoPublish) {
    foreach ($s in @(@('carve', 'src/Carve.Server'), @('patina', 'src/Patina.Server'))) {
        $running = Get-CimInstance Win32_Process -Filter "Name='$($s[0]).exe'" |
            Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith((Join-Path $Servers $s[0]), [StringComparison]::OrdinalIgnoreCase) }
        foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false }
        dotnet publish (Join-Path $root $s[1]) -c Release -o (Join-Path $Servers $s[0]) --nologo -v q 2>&1 | ForEach-Object { Write-Host $_ }
        if ($LASTEXITCODE -ne 0) { throw "publish of $($s[0]) failed" }
    }
}

# ConvertTo-Json writes the paths' backslashes escaped, as JSON needs.
@{ mcpServers = [ordered]@{
    carve  = @{ command = (Join-Path $Servers 'carve/carve.exe'); args = @(); env = @{ UpdateCheck = 'false' } }
    patina = @{ command = (Join-Path $Servers 'patina/patina.exe'); args = @(); env = @{ UpdateCheck = 'false' } } } } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Round '.mcp.json') -Encoding utf8NoBOM

$session = [guid]::NewGuid().ToString()
$common = '--model claude-opus-5-5 --allowedTools "mcp__carve__*" "mcp__patina__*" --tools "" --mcp-config .mcp.json --strict-mcp-config --output-format stream-json --verbose'
@"
@echo off
rem One fresh headless session in this folder: brief 1, then brief 2 resumed in the same session. Model pinned to claude-opus-5-5 (the person's
rem condition of 2026-12-01), --strict-mcp-config with carve's and patina's tools allowed, no built-in tool at all (--tools ""), each prompt on stdin.
cd /d "%~dp0"
claude -p --session-id $session $common < prompt.txt > transcript.jsonl 2> stderr.txt
claude -p --resume $session $common < prompt-2.txt >> transcript.jsonl 2>> stderr.txt
"@ | Set-Content (Join-Path $Round 'run-session.cmd') -Encoding ascii

Write-Output $Round
