<#
.SYNOPSIS
    T-296: makes the folder of one part-functions acceptance round (M-36).
.DESCRIPTION
    -Round is the folder to make. It gets prompt.txt and prompt-2.txt (the two briefs, scripts/parts-round/), .mcp.json for carve published (Release)
    from this worktree into -Servers (not the published copy in %LOCALAPPDATA%\carve-mcp), and run-session.cmd: one headless session in the folder for
    brief 1 and a resumed one for brief 2 (which starts with carve's model empty), the model pinned by -Model (claude-opus-5-5 for round 1,
    claude-sonnet-5-5 for round 2), carve's tools and Read, Write and Edit only. There is no start file: the room is built from an empty model.
    -NoPublish reuses the server already in -Servers.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Round,
    [ValidateSet('claude-opus-5-5', 'claude-sonnet-5-5')][string]$Model = 'claude-opus-5-5',
    [string]$Servers = (Join-Path $env:TEMP 'carve-m36-t296'),
    [switch]$NoPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$here = Join-Path $PSScriptRoot 'parts-round'
New-Item -ItemType Directory -Force $Round | Out-Null
$Round = (Resolve-Path $Round).Path

foreach ($f in 'prompt.txt', 'prompt-2.txt') { Copy-Item (Join-Path $here $f) (Join-Path $Round $f) -Force }

if (-not $NoPublish) {
    $running = Get-CimInstance Win32_Process -Filter "Name='carve.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith((Join-Path $Servers 'carve'), [StringComparison]::OrdinalIgnoreCase) }
    foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false }
    dotnet publish (Join-Path $root 'src/Carve.Server') -c Release -o (Join-Path $Servers 'carve') --nologo -v q 2>&1 | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'publish of carve failed' }
}

# ConvertTo-Json writes the path's backslashes escaped, as JSON needs.
@{ mcpServers = @{ carve = @{ command = (Join-Path $Servers 'carve/carve.exe'); args = @(); env = @{ UpdateCheck = 'false' } } } } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Round '.mcp.json') -Encoding utf8NoBOM

$session = [guid]::NewGuid().ToString()
$common = "--model $Model --allowedTools `"mcp__carve__*`" Read Write Edit --tools `"Read,Write,Edit`" --mcp-config .mcp.json --strict-mcp-config --output-format stream-json --verbose"
@"
@echo off
rem One fresh headless session in this folder: brief 1, then brief 2 resumed in the same session (carve's server restarts empty). Model pinned to $Model,
rem --strict-mcp-config with carve's tools allowed, file tools Read, Write and Edit only (the prompt holds every path to this folder), each prompt on stdin.
cd /d "%~dp0"
claude -p --session-id $session $common < prompt.txt > transcript.jsonl 2> stderr.txt
claude -p --resume $session $common < prompt-2.txt >> transcript.jsonl 2>> stderr.txt
"@ | Set-Content (Join-Path $Round 'run-session.cmd') -Encoding ascii

Write-Output $Round
