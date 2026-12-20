<#
.SYNOPSIS
    T-318 (Sonnet 5.5): makes the folder of one finishing acceptance round (the planter: solidify, bevel, export).
.DESCRIPTION
    -Round is the folder to make, an absolute path (G:\My Drive\artifacts\carve\M-14\T-318\round-N or under artifacts/). It gets prompt.txt,
    .mcp.json for carve published (Release) from this worktree into -Servers (not the published copy in %LOCALAPPDATA%\carve-mcp), and
    run-session.cmd (one headless session, model pinned with --model, carve only, no built-in tools: the brief needs no file tool; it opens planter-start.carve).
    Check a finished round with: $env:CARVE_FINISH_ACCEPTANCE_RUN = <round>; dotnet test tests/Carve.FinishAcceptance.Tests.
    -NoPublish reuses the server already in -Servers (the negatives do).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Round,
    [string]$Servers = (Join-Path $env:TEMP 'carve-m14-t318'),
    [string]$Model = 'claude-sonnet-5-5',
    [switch]$NoPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not [IO.Path]::IsPathRooted($Round)) { throw "-Round must be absolute: $Round" }
New-Item -ItemType Directory -Force $Round | Out-Null
$Round = (Resolve-Path $Round).Path
Copy-Item (Join-Path $PSScriptRoot 'finish-round/prompt.txt') (Join-Path $Round 'prompt.txt') -Force
Copy-Item (Join-Path $PSScriptRoot 'finish-round/planter-start.carve') (Join-Path $Round 'planter-start.carve') -Force

if (-not $NoPublish) {
    $running = Get-CimInstance Win32_Process -Filter "Name='carve.exe'" |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith((Join-Path $Servers 'carve'), [StringComparison]::OrdinalIgnoreCase) }
    foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false }
    dotnet publish (Join-Path $root 'src/Carve.Server') -c Release -o (Join-Path $Servers 'carve') --nologo -v q 2>&1 | ForEach-Object { Write-Host $_ }
    if ($LASTEXITCODE -ne 0) { throw 'publish of carve failed' }
}

@{ mcpServers = @{ carve = @{ command = (Join-Path $Servers 'carve/carve.exe'); args = @(); env = @{ UpdateCheck = 'false' } } } } |
    ConvertTo-Json -Depth 5 | Set-Content (Join-Path $Round '.mcp.json') -Encoding utf8NoBOM

@"
@echo off
rem One fresh headless session in this folder: model pinned to $Model, no built-in tools, carve's tools only (T-318's run conditions).
cd /d "%~dp0"
claude -p --model $Model --tools "" --allowedTools "mcp__carve__*" --mcp-config .mcp.json --strict-mcp-config --output-format stream-json --verbose < prompt.txt > transcript.jsonl 2> stderr.txt
"@ | Set-Content (Join-Path $Round 'run-session.cmd') -Encoding ascii

Write-Output $Round
