#ifndef PayloadDir
  #error PayloadDir must point to the verified portable build.
#endif
#ifndef SetupOutputDir
  #error SetupOutputDir must point to the release directory.
#endif
#define AppVersion GetVersionNumbersString(PayloadDir + "\InkFlow.exe")
#ifdef TestInstall
  #define ProductId "InkFlow.SetupTest"
  #define ProductName "InkFlow Setup Test"
  #define SetupName "InkFlow-Setup-Test"
  #define RunningMutex "Local\InkFlow.SetupTest.Running"
#else
  #define ProductId "{{7D187D56-4E7B-4895-AF80-ACCA18DC2D75}"
  #define ProductName "InkFlow"
  #define SetupName "InkFlow-Setup-" + AppVersion + "-win-x64"
  #define RunningMutex "Local\InkFlow.Running"
#endif

[Setup]
AppId={#ProductId}
AppName={#ProductName}
AppVersion={#AppVersion}
AppPublisher=S4SahilXO
AppPublisherURL=https://github.com/S4SahilXO/InkFlow
AppSupportURL=https://github.com/S4SahilXO/InkFlow/issues
DefaultDirName={localappdata}\Programs\{#ProductName}
DefaultGroupName={#ProductName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19044
OutputDir={#SetupOutputDir}
OutputBaseFilename={#SetupName}
SetupIconFile=..\src\InkFlow\Resources\InkFlow.ico
UninstallDisplayIcon={app}\InkFlow.exe
UninstallDisplayName={#ProductName}
WizardStyle=modern dynamic
DisableWelcomePage=no
Compression=lzma2
SolidCompression=yes
AppMutex={#RunningMutex}
SetupMutex=Local\{#ProductName}.Setup
CloseApplications=no
RestartApplications=no
AlwaysRestart=no
UsePreviousAppDir=yes
UsePreviousTasks=yes
VersionInfoDescription={#ProductName} Setup
VersionInfoVersion={#AppVersion}

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\InkFlow.exe"; DestDir: "{app}"
Source: "{#PayloadDir}\InkFlow.exe.config"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#ProductName}"; Filename: "{app}\InkFlow.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{#ProductName}"; Filename: "{app}\InkFlow.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\InkFlow.exe"; Description: "Launch InkFlow"; Flags: nowait postinstall skipifsilent unchecked

[Code]
function InitializeSetup: Boolean;
begin
  Result := IsDotNetInstalled(net481, 0);
  if not Result then
    SuppressibleMsgBox('InkFlow requires Microsoft .NET Framework 4.8.1. Install it from Microsoft, then run Setup again.', mbError, MB_OK, IDOK);
end;
