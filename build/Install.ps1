[CmdletBinding(SupportsShouldProcess = $true)]
param([switch]$DesktopShortcut)
$ErrorActionPreference = 'Stop'
$installDirectory = [System.IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\InkFlow'))
$programsDirectory = [System.IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
if (![string]::Equals((Split-Path -Parent $installDirectory), $programsDirectory, [StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid per-user installation directory.' }
$manifestPath = Join-Path $PSScriptRoot 'package.json'
if (!(Test-Path -LiteralPath $manifestPath)) { throw 'Run this script from the extracted InkFlow installer package.' }
$package = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json
$expectedNames = @('InkFlow.exe','InkFlow.exe.config')
if ($package.Application -ne 'InkFlow' -or $package.Schema -ne 1 -or @($package.Files).Count -ne 2) { throw 'Invalid package manifest.' }
foreach ($name in $expectedNames) {
    $entry = @($package.Files | Where-Object { $_.Name -ceq $name })
    if ($entry.Count -ne 1) { throw 'Invalid package file list.' }
    $source = Join-Path $PSScriptRoot $name
    if (!(Test-Path -LiteralPath $source -PathType Leaf) -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -cne $entry[0].Sha256) { throw "Package integrity check failed: $name" }
}
if ((Test-Path -LiteralPath $installDirectory) -and @(Get-ChildItem -LiteralPath $installDirectory -Force).Count -gt 0) { throw "Destination is not empty. Existing files will not be overwritten: $installDirectory" }
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'InkFlow.lnk'
if ($DesktopShortcut -and (Test-Path -LiteralPath $shortcutPath)) { throw 'An InkFlow desktop shortcut already exists. It will not be overwritten.' }
if (!$PSCmdlet.ShouldProcess($installDirectory, 'Install InkFlow for the current user without starting it')) { return }
$created = New-Object 'System.Collections.Generic.List[string]'
$madeDirectory = !(Test-Path -LiteralPath $installDirectory)
$shortcutCreated = $false
try {
    New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
    foreach ($name in $expectedNames) {
        $target = Join-Path $installDirectory $name
        [System.IO.File]::Copy((Join-Path $PSScriptRoot $name), $target, $false)
        $created.Add($target)
    }
    if ($DesktopShortcut) {
        $shell = New-Object -ComObject WScript.Shell
        try {
            $shortcut = $shell.CreateShortcut($shortcutPath)
            $shortcut.TargetPath = Join-Path $installDirectory 'InkFlow.exe'
            $shortcut.WorkingDirectory = $installDirectory
            $shortcut.Description = 'InkFlow private desktop annotations'
            $shortcut.Save(); $shortcutCreated = $true
        } finally { if ($null -ne $shortcut) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) }; [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) }
    }
    Write-Output "Installed to $installDirectory. The application was not started."
    Write-Output 'No startup entry, registry entry, service, update task or security-setting change was created.'
} catch {
    if ($shortcutCreated -and (Test-Path -LiteralPath $shortcutPath)) { Remove-Item -LiteralPath $shortcutPath }
    foreach ($path in $created) { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path } }
    if ($madeDirectory -and (Test-Path -LiteralPath $installDirectory) -and @(Get-ChildItem -LiteralPath $installDirectory -Force).Count -eq 0) { Remove-Item -LiteralPath $installDirectory }
    throw
}
