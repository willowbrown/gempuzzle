; Inno Setup script for the Unity version's Windows installer (ManaPuzzle-Setup.exe).
; Build:  iscc /DAppVersion=1.0.0 /DSourceDir=..\Build /DOutDir=..\..\dist ManaPuzzleUnity\installer\ManaPuzzle.iss
; SourceDir is the folder made by Unity: Mana Puzzle > Build Windows player (ManaPuzzleUnity\Build).

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\Build"
#endif
#ifndef OutDir
  #define OutDir "..\..\dist"
#endif

[Setup]
AppId={{6D2F9C48-1A7B-4E35-B0C6-92E4D8A13F57}
AppName=Mana Puzzle
AppVersion={#AppVersion}
AppVerName=Mana Puzzle {#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://github.com/willowbrown/gempuzzle
AppSupportURL=https://github.com/willowbrown/gempuzzle/issues
AppUpdatesURL=https://github.com/willowbrown/gempuzzle/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Mana Puzzle
DefaultGroupName=Mana Puzzle
DisableProgramGroupPage=yes
; installs for just you without asking for admin rights; the dialog lets people choose "all users" instead
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutDir}
OutputBaseFilename=ManaPuzzle-Setup
SetupIconFile=ManaPuzzle.ico
UninstallDisplayIcon={app}\ManaPuzzle.exe
UninstallDisplayName=Mana Puzzle
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Mana Puzzle"; Filename: "{app}\ManaPuzzle.exe"; IconFilename: "{app}\ManaPuzzle.exe"
Name: "{autodesktop}\Mana Puzzle"; Filename: "{app}\ManaPuzzle.exe"; IconFilename: "{app}\ManaPuzzle.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ManaPuzzle.exe"; Description: "Start Mana Puzzle"; Flags: nowait postinstall skipifsilent
