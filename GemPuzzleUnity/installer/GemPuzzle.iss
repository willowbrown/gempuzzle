; Inno Setup script for the Unity version's Windows installer (GemPuzzle-Setup.exe).
; Build:  iscc /DAppVersion=3.0.0 /DSourceDir=..\Build /DOutDir=..\..\dist GemPuzzleUnity\installer\GemPuzzle.iss
; SourceDir is the folder made by Unity: Gem Puzzle > Build Windows player (GemPuzzleUnity\Build).

#ifndef AppVersion
  #define AppVersion "3.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\Build"
#endif
#ifndef OutDir
  #define OutDir "..\..\dist"
#endif

[Setup]
AppId={{B7E4A1D2-5C39-4F6A-8E21-3D9C0A7F5B64}
AppName=Gem Puzzle
AppVersion={#AppVersion}
AppVerName=Gem Puzzle {#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/gempuzzle/
AppSupportURL=https://github.com/willowbrown/gempuzzle/issues
AppUpdatesURL=https://github.com/willowbrown/gempuzzle/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Gem Puzzle
DefaultGroupName=Gem Puzzle
DisableProgramGroupPage=yes
; installs for just you without asking for admin rights; the dialog lets people choose "all users" instead
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutDir}
OutputBaseFilename=GemPuzzle-Setup
SetupIconFile=GemPuzzle.ico
UninstallDisplayIcon={app}\GemPuzzle.exe
UninstallDisplayName=Gem Puzzle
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
Name: "{autoprograms}\Gem Puzzle"; Filename: "{app}\GemPuzzle.exe"; IconFilename: "{app}\GemPuzzle.exe"
Name: "{autodesktop}\Gem Puzzle"; Filename: "{app}\GemPuzzle.exe"; IconFilename: "{app}\GemPuzzle.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GemPuzzle.exe"; Description: "Start Gem Puzzle"; Flags: nowait postinstall skipifsilent
