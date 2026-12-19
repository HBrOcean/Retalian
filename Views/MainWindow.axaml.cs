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
    private bool _working;
    private CancellationTokenSource? _cts;
    private List<ArchiveEntry> _allEntries = new();

    public MainWindow()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);

        // 支持命令行直接打开：Retalian --open <压缩包>
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, "--open");
        if (i >= 0 && i + 1 < args.Length && File.Exists(args[i + 1]))
        {
            var path = args[i + 1];
            Opened += async (_, _) => await LoadFileAsync(path);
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
        var files = e.Data.GetFiles();
        e.DragEffects = files != null && files.Any() ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void OnDragLeave(object? sender, DragEventArgs e) { }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        var files = e.Data.GetFiles();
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
        _currentPath = path;
        EmptyPanel.IsVisible = false;
        LoadedPanel.IsVisible = true;

        FileName.Text = Path.GetFileName(path);
        ChipFmt.Text = "读取中…";
        ChipSize.Text = "";
        ChipCount.Text = "";
        CountChip.Text = "…";
        StatusText.Text = "正在读取压缩包…";
        OutPathBox.Text = DefaultOutDir(path);
        SearchBox.Text = "";
        _allEntries = new List<ArchiveEntry>();
        EntryList.ItemsSource = null;
        Progress.IsVisible = false;
        Progress.Value = 0;

        var info = await _engine.ListAsync(path);
        _info = info;

        if (!string.IsNullOrEmpty(info.Error))
        {
            ChipFmt.Text = "—";
            StatusText.Text = info.Error;
            return;
        }

        ChipFmt.Text = info.Label;
        ChipSize.Text = ArchiveEntry.FormatSize(info.PhysicalSize);
        ChipCount.Text = $"{info.FileCount} 个文件";
        _allEntries = info.Entries.Where(e => !e.IsDir).ToList();
        EntryList.ItemsSource = _allEntries;
        CountChip.Text = $"{_allEntries.Count} 项";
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
            ExtractButton.IsEnabled = true;
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        try { _cts?.Cancel(); } catch { /* ignore */ }
        base.OnClosing(e);
    }
}
