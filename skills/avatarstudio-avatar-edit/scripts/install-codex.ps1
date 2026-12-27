param([Parameter(Mandatory)][string]$Root)
& (Join-Path $PSScriptRoot 'install.ps1') -Target Codex -Root $Root