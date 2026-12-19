; Instalador do Battery Widget (Inno Setup 6). Instala por usuario, sem precisar de administrador.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6B7E2C1A-4F3D-4B8E-9C2A-BA77E21D9F10}
AppName=Battery Widget
AppVersion={#AppVersion}
AppPublisher=BrunoRS29
AppPublisherURL=https://github.com/BrunoRS29/battery-widget
DefaultDirName={localappdata}\Programs\BatteryWidget
DefaultGroupName=Battery Widget
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=BatteryWidget-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
UninstallDisplayIcon={app}\BatteryWidget.exe
MinVersion=10.0

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "autostart"; Description: "Iniciar com o Windows"; GroupDescription: "Opcoes:"
Name: "desktopicon"; Description: "Criar atalho na area de trabalho"; GroupDescription: "Opcoes:"; Flags: unchecked

[Files]
Source: "..\bin\BatteryWidget.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Battery Widget"; Filename: "{app}\BatteryWidget.exe"
Name: "{group}\Desinstalar Battery Widget"; Filename: "{uninstallexe}"
Name: "{userdesktop}\Battery Widget"; Filename: "{app}\BatteryWidget.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BatteryWidget"; ValueData: """{app}\BatteryWidget.exe"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\BatteryWidget.exe"; Description: "Abrir o Battery Widget"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM BatteryWidget.exe /F"; Flags: runhidden; RunOnceId: "KillWidget"

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\BatteryWidget"
