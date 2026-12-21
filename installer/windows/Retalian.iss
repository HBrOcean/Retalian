; Retalian Windows 安装包脚本（Inno Setup 6.3+）
; 由 tools/package.py 调用：
;   ISCC /DAppVersion=<版本> /DAppArch=x64|arm64 /DPublishDir=<发布目录> /DOutputDir=<输出目录> Retalian.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppArch
  #define AppArch "x64"
#endif
#ifndef PublishDir
  #define PublishDir "..\..\publish\win-" + AppArch
#endif
#ifndef OutputDir
  #define OutputDir "..\..\publish\out"
#endif

#if AppArch == "arm64"
  #define ArchAllowed "arm64"
  #define ArchInstallMode "arm64"
#else
  ; x64 安装包不在 ARM64 上运行（ARM64 有独立安装包）
  #define ArchAllowed "x64compatible and not arm64"
  #define ArchInstallMode "x64compatible"
#endif

[Setup]
AppId={{8F3C2D5A-7B61-4C2E-9A4B-3E6D1F0C9A72}
AppName=Retalian
AppVersion={#AppVersion}
AppVerName=Retalian {#AppVersion}
AppPublisher=HBrOcean
AppPublisherURL=https://github.com/HBrOcean/Retalian
AppSupportURL=https://github.com/HBrOcean/Retalian/issues
AppUpdatesURL=https://github.com/HBrOcean/Retalian/releases
VersionInfoVersion={#AppVersion}
VersionInfoCompany=HBrOcean
VersionInfoDescription=Retalian Setup
DefaultDirName={autopf}\Retalian
DefaultGroupName=Retalian
DisableProgramGroupPage=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed={#ArchAllowed}
ArchitecturesInstallIn64BitMode={#ArchInstallMode}
OutputDir={#OutputDir}
OutputBaseFilename=Retalian-win-{#AppArch}-setup
SetupIconFile=..\..\Assets\retalian.ico
UninstallDisplayIcon={app}\Retalian.exe
UninstallDisplayName=Retalian
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\Retalian.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Retalian"; Filename: "{app}\Retalian.exe"
Name: "{autodesktop}\Retalian"; Filename: "{app}\Retalian.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Retalian.exe"; Description: "{cm:LaunchProgram,Retalian}"; Flags: nowait postinstall skipifsilent
