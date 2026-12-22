; Inno Setup for Ashen Crown.
; At the start it asks: install only for me (no administrator, in %LOCALAPPDATA%\Programs, the default)
; or for all users (administrator, in Program Files). Command line: /CURRENTUSER or /ALLUSERS.
; The app updates itself by replacing its files in this folder (it downloads the portable release file
; by its exact name, never the Setup), so in an all-users install the folder is made writable for users.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\app"
#endif

[Setup]
AppId={{9979970F-D9EF-5F8C-B773-67DA472F12B0}
AppName=Ashen Crown
AppVersion={#AppVersion}
AppVerName=Ashen Crown {#AppVersion}
AppPublisher=polemarxos
AppPublisherURL=https://polemarxos.github.io/app/ashen-crown/
AppSupportURL=https://github.com/polemarxos/Ashen-Crown/issues
DefaultDirName={autopf}\Ashen Crown
DefaultGroupName=Ashen Crown
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
UsePreviousPrivileges=yes
OutputDir=..\dist
OutputBaseFilename=AshenCrown-Setup-{#AppVersion}
SetupIconFile=icon.ico
UninstallDisplayIcon={app}\AshenCrown.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no

[Languages]
#if FileExists(CompilerPath + "Languages\Unofficial\Greek.isl")
Name: "greek"; MessagesFile: "compiler:Languages\Unofficial\Greek.isl"
#elif FileExists(CompilerPath + "Languages\Greek.isl")
Name: "greek"; MessagesFile: "compiler:Languages\Greek.isl"
#endif
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
; Self-update writes here, also in an all-users install.
Name: "{app}"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[UninstallDelete]
; Files the app made itself (update leftovers, downloaded tools, settings, logs)
Type: files; Name: "{app}\AshenCrown*.old*"
Type: files; Name: "{app}\*.old.exe"
Type: filesandordirs; Name: "{app}\AshenCrown_Data"
Type: filesandordirs; Name: "{app}\MonoBleedingEdge"
Type: filesandordirs; Name: "{app}\D3D12"

[Icons]
Name: "{group}\Ashen Crown"; Filename: "{app}\AshenCrown.exe"
Name: "{group}\{cm:UninstallProgram,Ashen Crown}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Ashen Crown"; Filename: "{app}\AshenCrown.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\AshenCrown.exe"; Description: "{cm:LaunchProgram,Ashen Crown}"; Flags: nowait postinstall skipifsilent shellexec
