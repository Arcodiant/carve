<#
.SYNOPSIS
    T-216 (Opus): makes the folder of one shape tools acceptance round.
.DESCRIPTION
    -Round is the folder to make, an absolute path outside the worktree's artifacts/. It gets planted/barrel-start.carve (the plant,
    tests/Carve.Core.Tests/Fixtures/barrel-start.carve), prompt.txt, .mcp.json for carve published (Release) from this worktree into
    -Servers (not the published copy in %LOCALAPPDATA%\carve-mcp), and run-session.cmd (one headless session, model pinned, carve only).
    Check a finished round with: $env:CARVE_SHAPES_RUN = <round>; dotnet test tests/Carve.ShapesAcceptance.Tests.
    -NoPublish reuses the server already in -Servers.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Round,
    [string]$Servers = (Join-Path $env:TEMP 'carve-m10-t216'),
    [switch]$NoPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not [IO.Path]::IsPathRooted($Round)) { throw "-Round must be absolute: $Round" }
New-Item -ItemType Directory -Force (Join-Path $Round 'planted') | Out-Null
$Round = (Resolve-Path $Round).Path

Copy-Item (Join-Path $root 'tests/Carve.Core.Tests/Fixtures/barrel-start.carve') (Join-Path $Round 'planted/barrel-start.carve') -Force
Copy-Item (Join-Path $PSScriptRoot 'shapes-round/prompt.txt') (Join-Path $Round 'prompt.txt') -Force

if (-not $NoPublish) {
    $running = Get-CimInstance Win32_Process -Filter "Name='carve.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith((Join-Path $Servers 'carve'), [StringComparison]::OrdinalIgnoreCase) }
    foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false }
    dotnet publish (Join-Path $root 'src/Carve.Server') -c Release -o (Join-Path $Servers 'carve') --nologo -v q 2>&1 | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'publish of carve failed' }
}

@{ mcpServers = @{ carve = @{ command = (Join-Path $Servers 'carve/carve.exe'); args = @(); env = @{ UpdateCheck = 'false' } } } } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Round '.mcp.json') -Encoding utf8NoBOM

@'
@echo off
rem One fresh headless session in this folder: model pinned to claude-opus-5-5, no built-in tools, carve's tools only (T-216's run conditions).
cd /d "%~dp0"
claude -p --model claude-opus-5-5 --tools "" --allowedTools "mcp__carve__*" --mcp-config .mcp.json --strict-mcp-config --output-format stream-json --verbose < prompt.txt > transcript.jsonl 2> stderr.txt
'@ | Set-Content (Join-Path $Round 'run-session.cmd') -Encoding ascii

Write-Output $Round
