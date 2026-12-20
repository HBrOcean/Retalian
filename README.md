# Retalian

> Retalian —— 极简解压器的 **Avalonia (.NET 8 / C#)** 图形界面版本。
> 无边框自绘标题栏，**拖动窗口**、**拖入文件**、**打开电脑上的文件**，一行 `dotnet run` 就能跑。

![empty](docs/screenshots/empty.png)
![loaded](docs/screenshots/loaded.png)

## 特性

| | |
|---|---|
| **拖动窗口** | 自定义无边框标题栏，按住标题栏任意空白处即可拖动窗口；双击切换最大化；右上角最小化 / 最大化 / 关闭 |
| **打开电脑里的文件** | ① 空态整块投放区 / 「选择文件」按钮调起系统文件选择器；② 把压缩包直接**拖进窗口**（Drag & Drop）；③ 命令行 `Retalian --open <路径>` |
| **选择解压位置** | 底部「解压到」输入框默认为压缩包同名目录，可手动修改或点「浏览」调起系统文件夹选择器 |
| **内容预览** | 列表展示压缩包内每个文件的相对路径与大小，顶部徽章显示格式 / 加密标记 / 压缩大小 / 文件数 / 解压后大小 |
| **搜索过滤** | 列表右上角搜索框实时过滤文件名 |
| **解压进度** | 解析 7-Zip 的 `-bsp1` 进度输出（`\r` / `\b` 分段），底部进度条 + 当前文件状态，解压中可随时点「取消」中断 |
| **支持格式** | zip / 7z / rar（含 RAR5）/ tar / gz / tgz / bz2 / xz / msi / cab / iso 等 7-Zip 支持的格式 |

## 运行

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows / Linux / macOS 均可）。

```bash
dotnet run                              # 启动，进入空态（拖入或选择文件）
dotnet run -- --open D:\demo.zip        # 启动并直接打开某个压缩包
dotnet build -c Release                 # 编译 Release
```

> Linux 无显卡环境（Xvfb / 远程桌面）下程序会自动切到 X11 软件渲染，避免黑屏。

## 发布 Windows 可执行文件

```bash
# 自包含单文件（目标机无需装 .NET，约 70~90 MB）
dotnet publish -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -o publish\win-x64

# 或框架依赖（更小，目标机需 .NET 8 运行时）
dotnet publish -c Release -r win-x64 --self-contained false ^
  -p:PublishSingleFile=true -o publish\win-x64-fd
```

也可以直接运行 `tools\publish_win.bat`（发布 + 打 zip 一步到位）。
发布目录里的 `Assets\` 文件夹（内含 `7z.exe` / `7z.dll`）需要和 exe 放在一起，不要删。

GitHub Actions 已配置在 `.github/workflows/build.yml`：push 到 `main` 自动构建，
打 `v*` 标签会自动创建 Release 并附 `Retalian-win-x64.zip`。

## 7-Zip 引擎查找顺序

1. 环境变量 `RETALIAN_7Z`（兼容旧名 `PEEL_7Z`）指向的 7z 可执行文件
2. 程序目录 `Assets/7z/7z.exe`（已随仓库内置 Windows 版 7z.exe + 7z.dll）
3. `PATH` 中的 `7z` / `7zz` / `7za`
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
│  └─ 7z/                     7z.exe + 7z.dll（Windows）
├─ docs/screenshots/          运行截图
├─ tools/publish_win.bat      Windows 一键发布
└─ .github/workflows/build.yml
```

## 前身：Python 版 Peel

Retalian 最初以 Python（PySide6）版 Peel 起步，本项目是它的 Avalonia（C#）重写版图形界面：
解压引擎逻辑（7-Zip `l -slt` 解析、
`x -bsp1` 进度切段、错误文案映射）与 PySide6 版保持一致，只是用 C# 重新实现，
不再依赖 Python 运行时。
