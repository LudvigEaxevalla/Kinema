; Inno Setup script for dist\Kinema-Setup.exe. publish.cmd runs it after filling dist\win-x64.
; Installs for the current user only, so Windows asks for no administrator rights.
#define Source "..\..\dist\win-x64"
#define Major
#define Minor
#define Build
#define Rev
#expr GetVersionComponents(Source + "\Kinema.exe", Major, Minor, Build, Rev)
#define Version Str(Major) + "." + Str(Minor) + "." + Str(Build)

[Setup]
AppId=KinemaStudio
AppName=Kinema
AppVersion={#Version}
AppVerName=Kinema {#Version}
AppPublisher=LudvigEaxevalla
AppPublisherURL=https://github.com/LudvigEaxevalla/Kinema
VersionInfoVersion={#Version}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DefaultDirName={autopf}\Kinema
DisableProgramGroupPage=yes
CloseApplications=yes
SetupIconFile=..\..\src\Kinema.Studio\kinema.ico
UninstallDisplayIcon={app}\Kinema.exe
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
OutputDir=..\..\dist
OutputBaseFilename=Kinema-Setup

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\Kinema"; Filename: "{app}\Kinema.exe"
Name: "{autodesktop}\Kinema"; Filename: "{app}\Kinema.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Kinema.exe"; Description: "{cm:LaunchProgram,Kinema}"; Flags: nowait postinstall skipifsilent
