; Inno Setup 6.3+. Built by packaging/build.ps1, which passes the /D values.
#ifndef AppName
  #error Run packaging/build.ps1
#endif

[Setup]
AppId={#AppGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Merabti
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
; Per-user install: no administrator prompt.
PrivilegesRequired=lowest
ArchitecturesAllowed=x86compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
SetupIconFile=..\src\MeraLang.App\Assets\MeraLang.ico
UninstallDisplayIcon={app}\MeraLang.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\MeraLang.Instance

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
#define Lang(str Code, str File) \
  FileExists(CompilerPath + "Languages\" + File + ".isl") ? \
  "Name: """ + Code + """; MessagesFile: ""compiler:Languages\" + File + ".isl""" : ""
#emit Lang("ar", "Arabic")
#emit Lang("fr", "French")
#emit Lang("es", "Spanish")
#emit Lang("pt", "BrazilianPortuguese")
#emit Lang("de", "German")
#emit Lang("zh", "ChineseSimplified")
#emit Lang("ru", "Russian")
#emit Lang("tr", "Turkish")
#emit Lang("ja", "Japanese")

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\win-arm64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; Check: IsArm64
Source: "{#PublishDir}\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; Check: UseX64
Source: "{#PublishDir}\win-x86\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs solidbreak; Check: UseX86

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\MeraLang.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\MeraLang.exe"; Tasks: desktopicon

[Registry]
; The app writes this value itself; only remove it on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#RunValue}"; Flags: dontcreatekey uninsdeletevalue
; Start with Windows is on from the first installation; an upgrade keeps the user's choice.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#RunValue}"; ValueData: """{app}\MeraLang.exe"" --tray"; Flags: uninsdeletevalue; Check: FreshInstall

[Run]
Filename: "{app}\MeraLang.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
function FreshInstall: Boolean;
begin
  Result := not FileExists(ExpandConstant('{userappdata}\{#RunValue}\settings.json'));
end;

function UseX64: Boolean;
begin
  Result := IsX64Compatible and not IsArm64;
end;

function UseX86: Boolean;
begin
  Result := not IsX64Compatible and not IsArm64;
end;
