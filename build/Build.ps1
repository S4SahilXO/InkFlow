[CmdletBinding()]
param([ValidateSet('Build','Test','Release')][string]$Task = 'Release', [switch]$CompileTestsOnly, [string]$OutputRoot = 'artifacts')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = [System.IO.Path]::GetFullPath((Join-Path $projectRoot $OutputRoot))
if (!$artifactRoot.StartsWith($projectRoot.TrimEnd('\') + '\', [System.StringComparison]::OrdinalIgnoreCase)) { throw 'OutputRoot must stay inside the InkFlow project.' }
$compilerPaths = @(
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$compiler = $compilerPaths | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$compiler) { throw 'No installed C# compiler found. Install an official .NET Framework development toolchain only with approval.' }
if ($compiler -like '*Framework64*') { throw 'A modern Roslyn C# compiler is required. No tool has been downloaded.' }
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$sourceDirectory = Join-Path $projectRoot 'src\InkFlow'
$releaseDirectory = Join-Path $artifactRoot 'portable'
$testDirectory = Join-Path $artifactRoot 'tests'
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
$references = @('mscorlib.dll','System.dll','System.Core.dll','System.Security.dll','System.Runtime.Serialization.dll','System.Xml.dll','System.Xaml.dll','System.Drawing.dll','System.Windows.Forms.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$referenceArguments = $references | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$sources = Get-ChildItem -LiteralPath $sourceDirectory -Recurse -Filter '*.cs' | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } | Select-Object -ExpandProperty FullName
$exe = Join-Path $releaseDirectory 'InkFlow.exe'
$arguments = @('/nologo','/noconfig','/nostdlib+','/langversion:latest','/platform:x64','/target:winexe','/optimize+','/warn:4','/warnaserror+',('/out:' + $exe), ('/win32manifest:' + (Join-Path $sourceDirectory 'app.manifest')), ('/win32icon:' + (Join-Path $sourceDirectory 'Resources\InkFlow.ico')), ('/resource:' + (Join-Path $sourceDirectory 'Resources\Theme.xaml') + ',InkFlow.Resources.Theme.xaml'), ('/resource:' + (Join-Path $sourceDirectory 'Resources\InkFlow.ico') + ',InkFlow.Resources.InkFlow.ico'))
& $compiler @arguments @referenceArguments @sources
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
Copy-Item -LiteralPath (Join-Path $sourceDirectory 'App.config') -Destination (Join-Path $releaseDirectory 'InkFlow.exe.config')
Write-Output "Built $exe"
if ($Task -in @('Test','Release')) {
    New-Item -ItemType Directory -Path $testDirectory -Force | Out-Null
    $testExe = Join-Path $testDirectory 'InkFlow.Tests.exe'
    $testSource = Join-Path $projectRoot 'tests\InkFlow.Tests\Program.cs'
    & $compiler '/nologo' '/noconfig' '/nostdlib+' '/langversion:latest' '/platform:x64' '/target:exe' '/warnaserror+' ('/out:' + $testExe) @referenceArguments ('/reference:' + $exe) $testSource
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    Copy-Item -LiteralPath $exe -Destination (Join-Path $testDirectory 'InkFlow.exe')
    if ($CompileTestsOnly) {
        Write-Warning 'Tests compiled only. Runtime tests were NOT executed; this is an unverified build.'
    } else {
        & $testExe (Join-Path $testDirectory 'data')
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
}
if ($Task -eq 'Release') {
    $archive = Join-Path $artifactRoot 'InkFlow-portable-win-x64.zip'
    Compress-Archive -LiteralPath @($exe, (Join-Path $releaseDirectory 'InkFlow.exe.config')) -DestinationPath $archive -Force
    $installerDirectory = Join-Path $artifactRoot 'installer'
    New-Item -ItemType Directory -Path $installerDirectory -Force | Out-Null
    foreach ($name in @('InkFlow.exe','InkFlow.exe.config')) { Copy-Item -LiteralPath (Join-Path $releaseDirectory $name) -Destination (Join-Path $installerDirectory $name) }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.ps1') -Destination (Join-Path $installerDirectory 'Install.ps1')
    $packageFiles = foreach ($name in @('InkFlow.exe','InkFlow.exe.config')) { [pscustomobject]@{ Name = $name; Sha256 = (Get-FileHash -LiteralPath (Join-Path $installerDirectory $name) -Algorithm SHA256).Hash } }
    [pscustomobject]@{ Application = 'InkFlow'; Schema = 1; Files = @($packageFiles) } | ConvertTo-Json -Depth 4 | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $installerDirectory 'package.json')
    $installerArchive = Join-Path $artifactRoot 'InkFlow-installer-win-x64.zip'
    Compress-Archive -LiteralPath @((Join-Path $installerDirectory 'InkFlow.exe'),(Join-Path $installerDirectory 'InkFlow.exe.config'),(Join-Path $installerDirectory 'Install.ps1'),(Join-Path $installerDirectory 'package.json')) -DestinationPath $installerArchive -Force
    & (Join-Path $PSScriptRoot 'PackageSource.ps1') -OutputRoot $OutputRoot
    @($exe, $archive, $installerArchive, (Join-Path $artifactRoot 'InkFlow-source.zip')) | ForEach-Object {
        $hash = Get-FileHash -LiteralPath $_ -Algorithm SHA256
        $hash.Hash + '  ' + [IO.Path]::GetFileName($hash.Path)
    } | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $artifactRoot 'SHA256SUMS.txt')
    Get-FileHash -LiteralPath $archive -Algorithm SHA256 | Format-List
    Write-Output "Portable release: $archive"
}
