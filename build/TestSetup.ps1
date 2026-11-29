[CmdletBinding()]
param([string]$OutputRoot = 'artifacts', [string]$InnoCompiler)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot $OutputRoot))
if (!$artifactRoot.StartsWith($projectRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'OutputRoot must stay inside InkFlow.' }
$testRoot = Join-Path $artifactRoot 'setup-smoke'
$destination = Join-Path $testRoot 'app'
$registryPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\InkFlow.SetupTest_is1'
$startLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'InkFlow Setup Test.lnk'
$desktopLink = Join-Path ([Environment]::GetFolderPath('Desktop')) 'InkFlow Setup Test.lnk'
if ((Test-Path -LiteralPath $destination) -or (Test-Path -LiteralPath $registryPath) -or (Test-Path -LiteralPath $startLink) -or (Test-Path -LiteralPath $desktopLink)) { throw 'An earlier setup test exists. Review it before rerunning with a fresh OutputRoot.' }
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
& (Join-Path $PSScriptRoot 'BuildSetup.ps1') -OutputRoot $OutputRoot -InnoCompiler $InnoCompiler -TestInstall
$setup = Join-Path $artifactRoot 'InkFlow-Setup-Test.exe'
function Run-Setup([string]$LogName) {
    $arguments = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-', ('/DIR="' + $destination + '"'), '/TASKS=desktopicon', ('/LOG="' + (Join-Path $testRoot $LogName) + '"'))
    $process = Start-Process -FilePath $setup -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    return $process.ExitCode
}
function Assert-Setup([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "FAIL $Name" }
    Write-Output "PASS $Name"
}
$guard = New-Object Threading.Mutex($false, 'Local\InkFlow.SetupTest.Running')
try {
    Assert-Setup ((Run-Setup 'blocked.log') -ne 0) 'Running-app guard blocks installation'
    Assert-Setup (!(Test-Path -LiteralPath $destination) -and !(Test-Path -LiteralPath $registryPath)) 'Blocked setup creates no installation'
} finally { $guard.Dispose() }
Assert-Setup ((Run-Setup 'install.log') -eq 0) 'First installation exits successfully'
foreach ($name in @('InkFlow.exe','InkFlow.exe.config')) {
    Assert-Setup ((Get-FileHash -LiteralPath (Join-Path $destination $name)).Hash -eq (Get-FileHash -LiteralPath (Join-Path $artifactRoot "portable\$name")).Hash) "Installed $name matches build"
}
$registration = Get-ItemProperty -LiteralPath $registryPath
$expectedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $artifactRoot 'portable\InkFlow.exe')).FileVersion
Assert-Setup ($registration.DisplayName -eq 'InkFlow Setup Test' -and $registration.DisplayVersion -eq $expectedVersion) 'Installed Apps registration has correct name and version'
$shell = New-Object -ComObject WScript.Shell
try {
    foreach ($path in @($startLink,$desktopLink)) {
        Assert-Setup ((Test-Path -LiteralPath $path) -and $shell.CreateShortcut($path).TargetPath -eq (Join-Path $destination 'InkFlow.exe')) 'Shortcut points to installed executable'
    }
} finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) }
$marker = Join-Path $destination 'keep-user-file.txt'
[IO.File]::WriteAllText($marker, 'Preserve unrelated files on upgrade and uninstall.')
Assert-Setup ((Run-Setup 'upgrade.log') -eq 0) 'Reinstallation/upgrade exits successfully'
Assert-Setup ([IO.File]::ReadAllText($marker) -eq 'Preserve unrelated files on upgrade and uninstall.') 'Upgrade preserves unrelated files'
$uninstaller = Join-Path $destination 'unins000.exe'
$process = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART', ('/LOG="' + (Join-Path $testRoot 'uninstall.log') + '"')) -WindowStyle Hidden -Wait -PassThru
Assert-Setup ($process.ExitCode -eq 0) 'Uninstall exits successfully'
Assert-Setup (!(Test-Path -LiteralPath (Join-Path $destination 'InkFlow.exe')) -and !(Test-Path -LiteralPath (Join-Path $destination 'InkFlow.exe.config'))) 'Uninstall removes installed app files'
Assert-Setup (!(Test-Path -LiteralPath $registryPath) -and !(Test-Path -LiteralPath $startLink) -and !(Test-Path -LiteralPath $desktopLink)) 'Uninstall removes registration and shortcuts'
Assert-Setup ([IO.File]::ReadAllText($marker) -eq 'Preserve unrelated files on upgrade and uninstall.') 'Uninstall preserves unrelated files'
Write-Output 'SETUP RESULT: 14 checks passed. Real InkFlow installation and profile were not modified.'
