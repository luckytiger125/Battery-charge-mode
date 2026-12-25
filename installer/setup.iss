#ifndef MyAppVersion
  #define MyAppVersion "2.1.0"
#endif

#define MyAppName "Battery Charge Mode"
#define MyAppPublisher "luckytiger125"
#define MyAppURL "https://github.com/luckytiger125/hp-battery-charge-mode"
#define MyAppExeName "BatteryChargeMode.exe"

[Setup]
AppId={{8F9C3A4E-2B57-4E91-9A7D-6E4C1B2D8F10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\BatteryChargeMode
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\release
OutputBaseFilename=BatteryChargeMode-v{#MyAppVersion}-Setup-win-x64
SetupIconFile=..\desktop\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "nouactask"; Description: "Register No-UAC Scheduled Task & Desktop Shortcut (Recommended / 免 UAC 桌面快捷方式)"; GroupDescription: "Startup & Elevation:"
Name: "autostart"; Description: "Launch automatically on Windows logon without UAC prompt (开机免 UAC 自启)"; GroupDescription: "Startup & Elevation:"; Flags: unchecked
Name: "desktopicon"; Description: "Create standard Desktop shortcut (requires UAC if No-UAC task is unchecked)"; GroupDescription: "Additional Icons:"; Flags: unchecked

[Files]
Source: "..\dist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--register-task"; Flags: runhidden waituntilterminated; Tasks: nouactask and not autostart
Filename: "{app}\{#MyAppExeName}"; Parameters: "--register-task --autostart"; Flags: runhidden waituntilterminated; Tasks: autostart
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--unregister-task"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveScheduledTask"
