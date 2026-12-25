using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Retalian.Services;

namespace Retalian.Views;

public partial class MainWindow : Window
{
    private readonly ArchiveEngine _engine = new();
    private ArchiveInfo? _info;
    private string? _currentPath;
    private string? _pendingOpen;
    private bool _working;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _loadCts;
    private List<ArchiveEntry> _allEntries = new();

    public MainWindow()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
        AddHandler(DragDrop.DropEvent, OnDrop);

        // 支持命令行直接打开：Retalian --open <压缩包>，以及双击关联文件时传入的裸路径 Retalian <压缩包>
        _pendingOpen = ResolveStartupFile(Environment.GetCommandLineArgs());
        Opened += async (_, _) =>
        {
            var path = _pendingOpen;
            _pendingOpen = null;
            if (path != null) await LoadFileAsync(path);
        };
    }

    // 系统文件打开事件（macOS Finder 双击/打开方式）在窗口已显示后到达时直接载入
    public void OpenArchive(string path)
    {
        if (!IsVisible)
        {
            _pendingOpen = path;
            return;
        }
        _ = LoadFileAsync(path);
    }

    private static string? ResolveStartupFile(string[] args)
    {
        for (var i = 1; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--open")
            {
                if (i + 1 < args.Length && TryResolveExistingFile(args[i + 1], out var opened)) return opened;
                i++;
                continue;
            }
            if (arg.StartsWith("--open=", StringComparison.Ordinal))
            {
                if (TryResolveExistingFile(arg["--open=".Length..], out var opened)) return opened;
                continue;
            }
            if (arg.StartsWith("--", StringComparison.Ordinal)) continue;
            if (TryResolveExistingFile(arg, out var path)) return path;
        }
        return null;
    }

    private static bool TryResolveExistingFile(string value, out string path)
    {
        path = "";
        var candidate = value.Trim().Trim('"');
        if (candidate.Length == 0) return false;
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri) && uri.IsFile)
            candidate = uri.LocalPath;
        try
        {
            if (!File.Exists(candidate)) return false;
            path = Path.GetFullPath(candidate);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---------------------------------------------------------------- 窗口拖动
    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        BeginMoveDrag(e);
    }

    private void Minimize_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    // ---------------------------------------------------------------- 打开文件
    private async void SelectFile_Click(object? sender, RoutedEventArgs e) => await PickFilesAsync();

    private void EmptyPanel_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            _ = PickFilesAsync();
    }

    private async Task PickFilesAsync()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择压缩包",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("压缩包")
                    {
                        Patterns = new[]
                        {
                            "*.zip", "*.7z", "*.rar", "*.tar", "*.gz", "*.tgz",
                            "*.bz2", "*.xz", "*.msi", "*.cab", "*.iso",
                        },
                    },
                    FilePickerFileTypes.All,
                },
            });
            var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            if (!string.IsNullOrEmpty(path)) await LoadFileAsync(path);
        }
        catch
        {
            // 某些无桌面环境（没有 portal）会抛异常
        }
    }

    // ---------------------------------------------------------------- 拖放
    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer?.TryGetFiles();
        e.DragEffects = files is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.DataTransfer?.TryGetFiles();
        if (files == null) return;
        foreach (var f in files)
        {
            var p = f.TryGetLocalPath();
            if (!string.IsNullOrEmpty(p) && File.Exists(p))
            {
                await LoadFileAsync(p);
                return;
            }
        }
    }

    // ---------------------------------------------------------------- 载入
    private static string DefaultOutDir(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? "";
        var name = Path.GetFileNameWithoutExtension(path);
        if (name.EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
            name = Path.GetFileNameWithoutExtension(name);
        return Path.Combine(dir, name);
    }

    private async Task LoadFileAsync(string path)
    {
        if (_working)
        {
            StatusText.Text = "正在解压，请先取消或等待完成";
            return;
        }

        // 取消上一次尚未完成的读取，避免快速连续打开时结果互相覆盖
        _loadCts?.Cancel();
        var loadCts = new CancellationTokenSource();
        _loadCts = loadCts;

        _currentPath = path;
        _info = null;
        EmptyPanel.IsVisible = false;
        LoadedPanel.IsVisible = true;

        FileName.Text = Path.GetFileName(path);
        ChipFmt.Text = "读取中…";
        ChipSize.Text = "";
        ChipCount.Text = "";
        ChipEnc.IsVisible = false;
        CountChip.Text = "…";
        StatusText.Text = "正在读取压缩包…";
        OutPathBox.Text = DefaultOutDir(path);
        SearchBox.Text = "";
        _allEntries = new List<ArchiveEntry>();
        EntryList.ItemsSource = null;
        Progress.IsVisible = false;
        Progress.Value = 0;
        ExtractButton.IsEnabled = false;

        var info = await _engine.ListAsync(path, loadCts.Token);
        if (!ReferenceEquals(_loadCts, loadCts) || loadCts.IsCancellationRequested) return;
        _info = info;

        if (!string.IsNullOrEmpty(info.Error))
        {
            ChipFmt.Text = "—";
            CountChip.Text = "0 项";
            StatusText.Text = info.Error;
            return;
        }

        ChipFmt.Text = info.Label;
        ChipEnc.IsVisible = info.HasEncrypted;
        ChipSize.Text = ArchiveEntry.FormatSize(info.PhysicalSize);
        ChipCount.Text = $"{info.FileCount} 个文件";
        _allEntries = info.Entries.Where(e => !e.IsDir).ToList();
        EntryList.ItemsSource = _allEntries;
        CountChip.Text = $"{_allEntries.Count} 项";
        ExtractButton.IsEnabled = true;
        StatusText.Text = $"准备就绪 · 解压后共 {ArchiveEntry.FormatSize(info.TotalSize)}";
    }

    private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_info == null) return;
        var q = SearchBox.Text?.Trim().ToLowerInvariant() ?? "";
        IReadOnlyList<ArchiveEntry> rows = string.IsNullOrEmpty(q)
            ? _allEntries
            : _allEntries.Where(x => x.RelPath.ToLowerInvariant().Contains(q)).ToList();
        EntryList.ItemsSource = rows;
        CountChip.Text = $"{rows.Count} 项";
    }

    // ---------------------------------------------------------------- 解压
    private async void BrowseOut_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var dirs = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "选择解压位置",
                AllowMultiple = false,
            });
            var p = dirs.Count > 0 ? dirs[0].TryGetLocalPath() : null;
            if (!string.IsNullOrEmpty(p)) OutPathBox.Text = p;
        }
        catch
        {
            // ignore
        }
    }

    private async void Extract_Click(object? sender, RoutedEventArgs e) => await StartExtractAsync();

    private async Task StartExtractAsync()
    {
        if (_working || _currentPath == null) return;
        var outdir = OutPathBox.Text?.Trim();
        if (string.IsNullOrEmpty(outdir))
        {
            StatusText.Text = "请先选择解压位置";
            return;
        }

        _working = true;
        ExtractButton.IsEnabled = false;
        CancelButton.IsVisible = true;
        CancelButton.IsEnabled = true;
        Progress.IsVisible = true;
        Progress.Value = 0;
        StatusText.Text = "正在解压…";
        _cts = new CancellationTokenSource();

        try
        {
            var (ok, err) = await _engine.ExtractAsync(_currentPath, outdir,
                (pct, name) => Dispatcher.UIThread.Post(() =>
                {
                    Progress.Value = pct;
                    if (pct >= 100 && string.IsNullOrEmpty(name)) return; // 100% 的收尾交给完成分支
                    StatusText.Text = string.IsNullOrEmpty(name)
                        ? $"正在解压 {pct}%"
                        : $"正在解压 {pct}% · {Path.GetFileName(name)}";
                }), _cts.Token);

            if (ok)
            {
                Progress.Value = 100;
                StatusText.Text = $"已解压到 {outdir}";
            }
            else
            {
                StatusText.Text = err;
            }
        }
        finally
        {
            _working = false;
            _cts.Dispose();
            _cts = null;
            CancelButton.IsVisible = false;
            ExtractButton.IsEnabled = _info != null && string.IsNullOrEmpty(_info.Error);
        }
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        if (!_working || _cts == null) return;
        CancelButton.IsEnabled = false;
        StatusText.Text = "正在取消…";
        _cts.Cancel();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        try { _loadCts?.Cancel(); } catch { /* ignore */ }
        try { _cts?.Cancel(); } catch { /* ignore */ }
        base.OnClosing(e);
    }
}
