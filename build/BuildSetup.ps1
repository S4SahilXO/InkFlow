[CmdletBinding()]
param([string]$OutputRoot = 'artifacts', [string]$InnoCompiler, [switch]$TestInstall)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot $OutputRoot))
if (!$artifactRoot.StartsWith($projectRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'OutputRoot must stay inside InkFlow.' }
if (!$InnoCompiler) {
    $candidates = @(
        (Join-Path $projectRoot 'artifacts\tools\InnoSetup\ISCC.exe'),
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    )
    $InnoCompiler = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if (!$InnoCompiler -or !(Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) { throw 'Inno Setup 6.6+ or 7 is required for Setup.exe. Install it from jrsoftware.org, or supply -InnoCompiler. No tools are automatically downloaded.' }
$payload = Join-Path $artifactRoot 'portable'
foreach ($name in @('InkFlow.exe','InkFlow.exe.config')) {
    if (!(Test-Path -LiteralPath (Join-Path $payload $name) -PathType Leaf)) { throw 'Build the portable application before packaging Setup.exe.' }
}
$arguments = @('/Qp', ('/DPayloadDir=' + $payload), ('/DSetupOutputDir=' + $artifactRoot))
if ($TestInstall) { $arguments += '/DTestInstall' }
& $InnoCompiler @arguments (Join-Path $PSScriptRoot 'InkFlow.iss')
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $payload 'InkFlow.exe')).FileVersion
$name = if ($TestInstall) { 'InkFlow-Setup-Test.exe' } else { "InkFlow-Setup-$version-win-x64.exe" }
$setup = Join-Path $artifactRoot $name
if (!(Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Setup executable was not generated.' }
Write-Output "Windows installer: $setup"
