; Reyvu v1.0.0-rc.2 — Inno Setup 6 Installer Script (Windows x64)
; Non-admin per-user install by default (dialog allows all-users override).

#define MyAppName "Reyvu"
#define MyAppVersion "1.0.0-rc.2"
#define MyAppPublisher "Furkan Eroglu"
#define MyAppURL "https://github.com/furkaneroglu/reyvu"
#define MyAppExeName "Reyvu.exe"
#define PublishDir "..\release\Reyvu-v1.0-RC2"

[Setup]
AppId={{8D6E4A7B-3F52-4A91-9C2D-7B4E6E51A904}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir=..\release
OutputBaseFilename=Reyvu-{#MyAppVersion}-Setup-win-x64
SetupIconFile=..\Reyvu\Assets\reyvu.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
DisableProgramGroupPage=yes
ShowLanguageDialog=auto

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[CustomMessages]
turkish.AssocM3u=M3U / M3U8 oynatma listelerini Reyvu ile ilişkilendir
english.AssocM3u=Associate M3U / M3U8 playlists with Reyvu
german.AssocM3u=M3U-/M3U8-Wiedergabelisten mit Reyvu verknüpfen
spanish.AssocM3u=Asociar listas M3U / M3U8 con Reyvu
french.AssocM3u=Associer les playlists M3U / M3U8 à Reyvu

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "assocm3u"; Description: "{cm:AssocM3u}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Optional .m3u / .m3u8 file association (per-user safe via HKA)
Root: HKA; Subkey: "Software\Classes\.m3u\OpenWithProgids"; ValueType: string; ValueName: "Reyvu.Playlist"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assocm3u
Root: HKA; Subkey: "Software\Classes\.m3u8\OpenWithProgids"; ValueType: string; ValueName: "Reyvu.Playlist"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assocm3u
Root: HKA; Subkey: "Software\Classes\Reyvu.Playlist"; ValueType: string; ValueName: ""; ValueData: "Reyvu Playlist"; Flags: uninsdeletekey; Tasks: assocm3u
Root: HKA; Subkey: "Software\Classes\Reyvu.Playlist\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Tasks: assocm3u
Root: HKA; Subkey: "Software\Classes\Reyvu.Playlist\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: assocm3u

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
