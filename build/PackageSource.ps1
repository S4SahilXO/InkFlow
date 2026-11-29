[CmdletBinding()]
param([string]$OutputRoot = 'artifacts')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot $OutputRoot))
if (!$artifactRoot.StartsWith($projectRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'OutputRoot must stay inside InkFlow.' }
New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null
$archivePath = Join-Path $artifactRoot 'InkFlow-source.zip'
$files = @('InkFlow.sln','README.md','DEVELOPMENT.md','SECURITY.md','.gitignore','docs\DEPENDENCIES.md','docs\PLAN.md','docs\USAGE.md') | ForEach-Object { Get-Item -LiteralPath (Join-Path $projectRoot $_) }
foreach ($folder in @('src','tests','build','design')) {
    $files += Get-ChildItem -LiteralPath (Join-Path $projectRoot $folder) -Recurse -File -Force | Where-Object { $_.FullName.Substring($projectRoot.Length + 1) -notmatch '(^|\\)(bin|obj|artifacts|\.git)(\\|$)' }
}
$stream = [IO.File]::Create($archivePath)
$zip = New-Object IO.Compression.ZipArchive $stream,([IO.Compression.ZipArchiveMode]::Create),$false
try {
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($projectRoot.Length + 1).Replace('\','/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, ('InkFlow/' + $relative), [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $zip.Dispose(); $stream.Dispose() }
$check = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $names = @($check.Entries | ForEach-Object { $_.FullName })
    foreach ($required in @('InkFlow/InkFlow.sln','InkFlow/src/InkFlow/App.cs','InkFlow/tests/InkFlow.Tests/Program.cs','InkFlow/.gitignore')) {
        if ($names -notcontains $required) { throw "Source archive is missing $required" }
    }
    if (@($names | Where-Object { $_ -match '(^|/)(bin|obj|artifacts|\.git|\.agents|\.codex)/|(^|/)\.\./|/docs/(ENVIRONMENT|VALIDATION|REPORT|RELEASE)\.md$' }).Count -gt 0) { throw 'Private, generated or unsafe paths in source archive.' }
} finally { $check.Dispose() }
Write-Output "Source release: $archivePath ($($names.Count) source/resource/documentation files; no generated test data)"
