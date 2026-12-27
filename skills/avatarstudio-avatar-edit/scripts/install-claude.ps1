param([Parameter(Mandatory)][string]$Root)
& (Join-Path $PSScriptRoot 'install.ps1') -Target Claude -Root $Root