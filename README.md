# Retalian

> Retalian —— 极简解压器的 **Avalonia (.NET 8 / C#)** 图形界面版本。
> 无边框自绘标题栏，**拖动窗口**、**拖入文件**、**打开电脑上的文件**，一行 `dotnet run` 就能跑。

![empty](docs/screenshots/empty.png)
![loaded](docs/screenshots/loaded.png)

## 特性

| | |
|---|---|
| **拖动窗口** | 自定义无边框标题栏，按住标题栏任意空白处即可拖动窗口；双击切换最大化；右上角最小化 / 最大化 / 关闭 |
| **打开电脑里的文件** | ① 空态整块投放区 / 「选择文件」按钮调起系统文件选择器；② 把压缩包直接**拖进窗口**（Drag & Drop）；③ **双击关联的压缩包**或在「打开方式」里选 Retalian，启动后自动载入该文件；④ 命令行 `Retalian --open <路径>` 或直接 `Retalian <路径>` |
| **选择解压位置** | 底部「解压到」输入框默认为压缩包同名目录，可手动修改或点「浏览」调起系统文件夹选择器 |
| **内容预览** | 列表展示压缩包内每个文件的相对路径与大小，顶部徽章显示格式 / 加密标记 / 压缩大小 / 文件数 / 解压后大小 |
| **搜索过滤** | 列表右上角搜索框实时过滤文件名 |
| **解压进度** | 解析 7-Zip 的 `-bsp1` 进度输出（`\r` / `\b` 分段），底部进度条 + 当前文件状态，解压中可随时点「取消」中断 |
| **支持格式** | zip / 7z / rar（含 RAR5）/ tar / gz / tgz / bz2 / xz / msi / cab / iso 等 7-Zip 支持的格式 |
| **多平台打包** | Windows（x64 / arm64）、Linux（x64 / arm64）、macOS（x64 / arm64）各自提供绿色包与安装包（setup.exe / deb+rpm / dmg），包内已内置对应平台的 7-Zip 引擎 |

## 运行

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows / Linux / macOS 均可）。
项目默认启用**自包含（Self-Contained）**：构建、运行、发布出来的程序都自带 .NET 运行时，**目标电脑无需安装 .NET 或 7-Zip**（SDK 只在开发机上需要）。

```bash
dotnet run                              # 启动，进入空态（拖入或选择文件）
dotnet run -- --open D:\demo.zip        # 启动并直接打开某个压缩包
dotnet build -c Release                 # 编译 Release（自包含，产物在 bin/Release/net8.0/<rid>/）
dotnet publish -c Release -o publish/app  # 默认发布为自包含单文件 exe（约 45 MB）
```

> Linux 无显卡环境（Xvfb / 远程桌面）下程序会自动切到 X11 软件渲染，避免黑屏。

## 安装包与多平台打包

### 安装程序（推荐）

| 平台 | 安装包 | 说明 |
|---|---|---|
| Windows x64 / ARM64 | `Retalian-win-x64-setup.exe` / `Retalian-win-arm64-setup.exe` | Inno Setup 安装向导（简体中文 / English）：默认装到 Program Files（也可选仅当前用户）、创建开始菜单快捷方式（桌面图标可选）、**文件关联**（注册到「打开方式」并把 .zip / .7z / .rar 等设为 Retalian，安装时可取消；若系统保留原有默认程序，右键 → 打开方式 → 选择 Retalian 并勾选“始终使用”）、带卸载程序（在「设置 → 应用」中卸载） |
| Linux x64 / ARM64 | `Retalian-linux-<arch>.deb` / `Retalian-linux-<arch>.rpm` | 安装到 `/usr/lib/retalian`，提供 `retalian` 命令、桌面菜单入口、压缩包 MIME 类型关联与 16–256px 图标。安装：`sudo apt install ./Retalian-linux-x64.deb` 或 `sudo dnf install ./Retalian-linux-x64.rpm` |
| macOS x64 / ARM64 | `Retalian-osx-x64.dmg` / `Retalian-osx-arm64.dmg` | 打开 DMG 把 `Retalian.app` 拖进「应用程序」；应用声明支持压缩包文档类型并处理系统文件打开事件，在 Finder 中双击压缩包或在「打开方式」里选择 Retalian 都会自动载入。应用为 ad-hoc 签名（未公证），首次打开需右键 → 打开（或执行 `xattr -dr com.apple.quarantine /Applications/Retalian.app`） |

### 绿色版压缩包

每个平台/架构同时提供免安装压缩包，均自带对应的 7-Zip 引擎，目标机无需安装 .NET 或 7-Zip：

| RID | 包 | 内容 | 内置 7-Zip 引擎 |
|---|---|---|---|
| win-x64 / win-arm64 | `Retalian-<rid>.zip` | `Retalian/`（exe + `Assets/`） | `7z.exe` + `7z.dll`（24.09；ARM64 为 26.06 原生版） |
| linux-x64 / linux-arm64 | `Retalian-<rid>.tar.gz` | `Retalian/`（可执行文件 + `Assets/`） | `7zzs` 静态版（26.06） |
| osx-x64 / osx-arm64 | `Retalian-<rid>.zip` | `Retalian.app` | `7zz`（26.06） |

版本号取自 `Retalian.csproj` 的 `<Version>`，打 `v*` 标签构建时以标签版本为准。

本地一键打包全部平台（产物在 `publish\out` 或 `publish/out`；`--installers` 只在对应宿主系统上构建安装包）：

```bat
tools\package_all.bat
```

```bash
tools/package_all.sh
```

也可以单独打包某个 RID（Windows 需先安装 [Inno Setup 6](https://jrsoftware.org/isdl.php)，Linux 需要 `dpkg-deb` 与 `rpmbuild`，macOS 使用系统自带的 `hdiutil` / `iconutil`）：

```bash
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -o publish\win-x64
python tools\package.py win-x64 publish\win-x64 publish\out --installers
```

> 绿色版程序目录里的 `Assets/` 文件夹（内含 7-Zip 引擎）需要和可执行文件放在一起，不要删。

GitHub Actions（`.github/workflows/build.yml`）以矩阵方式在对应系统上构建全部 6 个平台的绿色包与安装包：
push 到 `main` 产出各平台构建工件；打 `v*` 标签会额外创建 Release 并附上全部产物。

## 7-Zip 引擎查找顺序

1. 环境变量 `RETALIAN_7Z`（兼容旧名 `PEEL_7Z`）指向的 7z 可执行文件
2. 程序目录 `Assets/7z/` 下随包内置的引擎（Windows 为 `7z.exe` + `7z.dll`，Linux 为 `7zzs`，macOS 为 `7zz`）
3. `PATH` 中的 `7z` / `7zz` / `7zzs` / `7za`
4. Windows 下 `Program Files\7-Zip\7z.exe`

## 项目结构

```
Retalian/
├─ Program.cs                 入口；Linux 强制 X11 软件渲染
├─ App.axaml(.cs)             Fluent 浅色主题
├─ Views/
│  ├─ MainWindow.axaml        全部界面与样式（暖色极简主题）
│  └─ MainWindow.axaml.cs     窗口拖动 / 文件选择 / 拖放 / 列表 / 解压
├─ Services/
│  └─ ArchiveEngine.cs        7-Zip 封装：列表解析（-slt）、解压与进度
├─ Assets/
│  ├─ retalian.ico            应用图标
│  └─ 7z/                     随包 7-Zip 引擎（按 RID 分目录：win-* / linux-* / osx-*）
├─ installer/
│  └─ windows/
│     ├─ Retalian.iss         Inno Setup 安装脚本（x64 / arm64）
│     └─ ChineseSimplified.isl 安装向导简体中文语言文件
├─ docs/screenshots/          运行截图
├─ tools/
│  ├─ package.py              组装绿色包 + 原生安装包（setup.exe / deb / rpm / dmg）
│  ├─ package_all.bat         本地一键打包全部平台（Windows）
│  └─ package_all.sh          本地一键打包全部平台（Linux / macOS）
└─ .github/workflows/build.yml  多平台矩阵构建；v* 标签自动发 Release
```

## 前身：Python 版 Peel

Retalian 最初以 Python（PySide6）版 Peel 起步，本项目是它的 Avalonia（C#）重写版图形界面：
解压引擎逻辑（7-Zip `l -slt` 解析、
`x -bsp1` 进度切段、错误文案映射）与 PySide6 版保持一致，只是用 C# 重新实现，
不再依赖 Python 运行时。
