<#
.SYNOPSIS
    T-333 (Sonnet 5.5): makes the folder of one LODs acceptance round (a part tree given three LODs within budget and a collision mesh).
.DESCRIPTION
    -Round is the folder to make, an absolute path (G:\My Drive\artifacts\carve\M-12\T-334\round-N or under artifacts/). It gets prompt.txt, start.carve,
    .mcp.json for carve published (Release) from this worktree into -Servers (not the published copy in %LOCALAPPDATA%\carve-mcp), and
    run-session.cmd (one headless session, model pinned with --model, carve only, no built-in tools, the prompt on stdin).
    Check a finished round with: $env:CARVE_LODS_ACCEPTANCE_RUN = <round>; dotnet test tests/Carve.LodsAcceptance.Tests.
    -NoPublish reuses the server already in -Servers (the negatives do).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Round,
    [string]$Servers = (Join-Path $env:TEMP 'carve-m12-t333'),
    [string]$Model = 'claude-sonnet-5-5',
    [switch]$NoPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not [IO.Path]::IsPathRooted($Round)) { throw "-Round must be absolute: $Round" }
New-Item -ItemType Directory -Force $Round | Out-Null
$Round = (Resolve-Path $Round).Path
foreach ($f in 'prompt.txt', 'start.carve') { Copy-Item (Join-Path $PSScriptRoot "lods-round/$f") (Join-Path $Round $f) -Force }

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
rem One fresh headless session in this folder: model pinned to $Model, no built-in tools, carve's tools only (T-333's run conditions).
cd /d "%~dp0"
claude -p --model $Model --tools "" --allowedTools "mcp__carve__*" --mcp-config .mcp.json --strict-mcp-config --output-format stream-json --verbose < prompt.txt > transcript.jsonl 2> stderr.txt
"@ | Set-Content (Join-Path $Round 'run-session.cmd') -Encoding ascii

Write-Output $Round
