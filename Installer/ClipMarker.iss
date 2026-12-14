; 切り抜きマーカー (無料版) Inno Setup スクリプト
; 先に build.ps1 で publish\ を作ってから、このファイルをコンパイルする。
; 動作には .NET 11 Desktop Runtime (x64) が必要。

#define MyAppName "切り抜きマーカー (無料版)"
#define MyAppVersion "1.0.0"
#define MyAppExeName "ClipMarker.exe"
#define MyAppPublisher "oogamiyuta"

[Setup]
AppId={{8F3A2C41-6B7D-4E5A-9C10-2D4E6F8A0B12}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ClipMarker
DefaultGroupName={#MyAppName}
OutputBaseFilename=ClipMarker-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "desktopicon"; Description: "デスクトップにアイコンを作成する"; GroupDescription: "追加タスク:"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{#MyAppName} を起動する"; Flags: nowait postinstall skipifsilent
