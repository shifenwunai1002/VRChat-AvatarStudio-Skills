[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Codex','Claude','Unity')][string]$Target,
    [Parameter(Mandatory)][string]$Root
)
$ErrorActionPreference='Stop'
$src=(Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)).FullName
$base=Get-Item -LiteralPath $Root
if (!$base.PSIsContainer -or $base.FullName -eq $HOME -or !$base.Parent) {throw 'Choose a local project folder'}
function Assert-PlainPath($item) {
    while ($item) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw "Linked path $item"}
        $item=$item.Parent
    }
}
Assert-PlainPath $base
$rel=switch ($Target) {
    'Codex' {'.agents/skills/avatarstudio-avatar-edit'}
    'Claude' {'.claude/skills/avatarstudio-avatar-edit'}
    'Unity' {
        if (!(Test-Path -LiteralPath (Join-Path $base.FullName 'ProjectSettings/ProjectVersion.txt') -PathType Leaf) -or
            !(Test-Path -LiteralPath (Join-Path $base.FullName Assets) -PathType Container)) {throw 'Unity project required'}
        'Assets/Editor/AvatarStudioEdit'
    }
}
$manifest=Join-Path $src 'SHA256.csv'
$rows=@(Import-Csv -LiteralPath $manifest -Encoding UTF8)
if (@($rows | Where-Object { $_.Path -ceq 'LICENSE' }).Count -ne 1) {throw 'Missing or duplicate LICENSE'}
foreach ($r in $rows) {
    if (($r.Path -cnotin 'LICENSE','.gitignore' -and $r.Path -notmatch '^(scripts/|references/|unity/)?[a-zA-Z0-9_-]+[.][a-zA-Z0-9]+$') -or
        (Get-FileHash -LiteralPath (Join-Path $src $r.Path)).Hash -ne $r.SHA256) {throw "Release mismatch $($r.Path)"}
}
if ($Target -eq 'Unity') {
    $rows=@($rows|Where-Object {$_.Path -in 'unity/Analyze.cs','unity/Fit.cs'})
    if ($rows.Count -ne 2) {throw 'Incomplete Editor tool'}
} else {
    $rows = @($rows | Where-Object { $_.Path -cne '.gitignore' })
    $rows += [pscustomobject]@{Path='SHA256.csv';SHA256=(Get-FileHash -LiteralPath $manifest).Hash}
}
$dest=$base.FullName
foreach ($part in $rel.Split('/')) {
    $dest=Join-Path $dest $part
    if (Test-Path -LiteralPath $dest) {
        if ($part -eq $rel.Split('/')[-1]) {throw 'Existing destination, no overwrite'}
        Assert-PlainPath (Get-Item -LiteralPath $dest)
    } else {
        New-Item -ItemType Directory -Path $dest | Out-Null
    }
}
foreach ($r in $rows) {
    $sub=if ($Target -eq 'Unity') {Split-Path -Leaf $r.Path} else {$r.Path}
    $file=Join-Path $dest $sub
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)) | Out-Null
    [IO.File]::Copy((Join-Path $src $r.Path),$file,$false)
    if ((Get-FileHash -LiteralPath $file).Hash -ne $r.SHA256) {throw "Copy mismatch $sub"}
}
Write-Output "Verified $($rows.Count) files at $dest"