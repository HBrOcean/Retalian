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
ChangesAssociations=yes

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
chinesesimplified.AssocGroup=文件关联
chinesesimplified.AssocTask=将 Retalian 设为压缩包的打开方式（.zip / .7z / .rar 等）
english.AssocGroup=File associations
english.AssocTask=Associate Retalian with archive files (.zip, .7z, .rar, ...)

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "fileassoc"; Description: "{cm:AssocTask}"; GroupDescription: "{cm:AssocGroup}"; Flags: checkedonce

[Files]
Source: "{#PublishDir}\Retalian.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Retalian"; Filename: "{app}\Retalian.exe"
Name: "{autodesktop}\Retalian"; Filename: "{app}\Retalian.exe"; Tasks: desktopicon

[Registry]
; 压缩包 ProgID：右键“打开方式”与默认关联都指向 Retalian
Root: HKA; Subkey: "Software\Classes\Retalian.Archive"; ValueType: string; ValueName: ""; ValueData: "Retalian 压缩包"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Retalian.Archive\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Retalian.exe"",0"
Root: HKA; Subkey: "Software\Classes\Retalian.Archive\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Retalian.exe"" ""%1"""
; 注册到“打开方式”候选列表与 Windows 默认应用能力
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Retalian"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Retalian.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".zip"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".7z"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".rar"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".tar"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".gz"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".tgz"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".bz2"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".xz"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".cab"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\Retalian.exe\SupportedTypes"; ValueType: string; ValueName: ".iso"; ValueData: ""
Root: HKA; Subkey: "Software\Retalian\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "Retalian"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Retalian\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Retalian archive extractor"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".zip"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".7z"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".rar"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tar"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".gz"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tgz"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".bz2"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".xz"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".cab"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\Retalian\Capabilities\FileAssociations"; ValueType: string; ValueName: ".iso"; ValueData: "Retalian.Archive"
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Retalian"; ValueData: "Software\Retalian\Capabilities"; Flags: uninsdeletevalue
; 各压缩包扩展名的“打开方式”入口（始终注册），勾选关联任务时同时设为默认打开程序
Root: HKA; Subkey: "Software\Classes\.zip\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.7z\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.rar\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.tar\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.gz\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.tgz\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.bz2\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.xz\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.cab\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.iso\OpenWithProgids"; ValueType: string; ValueName: "Retalian.Archive"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.zip"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.7z"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.rar"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.tar"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.gz"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.tgz"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.bz2"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.xz"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.cab"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.iso"; ValueType: string; ValueName: ""; ValueData: "Retalian.Archive"; Flags: uninsdeletevalue; Tasks: fileassoc
[Run]
Filename: "{app}\Retalian.exe"; Description: "{cm:LaunchProgram,Retalian}"; Flags: nowait postinstall skipifsilent
