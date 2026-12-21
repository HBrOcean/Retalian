using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Retalian.Services;

public sealed class ArchiveEntry
{
    public string RelPath { get; init; } = "";
    public long Size { get; init; }
    public bool IsDir { get; init; }
    public bool Encrypted { get; init; }
    public string SizeText => FormatSize(Size);

    public static string FormatSize(long n)
    {
        if (n < 1024) return $"{n} B";
        double v = n;
        foreach (var unit in new[] { "KB", "MB", "GB", "TB" })
        {
            v /= 1024.0;
            if (v < 1024 || unit == "TB")
            {
                if (v >= 100) return $"{v:0} {unit}";
                if (v >= 10) return $"{v:0.0} {unit}";
                return $"{v:0.00} {unit}";
            }
        }
        return $"{v:0.00} TB";
    }
}

public sealed class ArchiveInfo
{
    public string FilePath { get; set; } = "";
    public string Format { get; set; } = "";
    public List<ArchiveEntry> Entries { get; } = new();
    public long TotalSize { get; set; }
    public long PhysicalSize { get; set; }
    public string Error { get; set; } = "";
    public bool HasEncrypted { get; set; }
    public int FileCount => Entries.Count(e => !e.IsDir);

    public string Label => Format switch
    {
        "zip" => "ZIP",
        "7z" => "7Z",
        "Rar5" => "RAR5",
        "rar" => "RAR",
        "gzip" => "GZIP",
        "bzip2" => "BZIP2",
        "xz" => "XZ",
        "zstd" => "ZSTD",
        "tar" => "TAR",
        "cab" => "CAB",
        "msi" => "MSI",
        "Compound" => "MSI",
        "iso" => "ISO",
        "" => "归档",
        var f => f.ToUpperInvariant(),
    };
}

/// <summary>封装 7-Zip 命令行：列举 + 解压 + 进度。</summary>
public sealed class ArchiveEngine
{
    private static readonly Regex PctRe = new(@"(\d{1,3})%", RegexOptions.Compiled);

    static ArchiveEngine()
    {
        // .NET Core 默认不含 GBK 等代码页，注册后才能解码中文 Windows 上的非 UTF-8 输出
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public string? Exe { get; }

    public ArchiveEngine()
    {
        Exe = Find7z();
    }

    private static string? Find7z()
    {
        var env = Environment.GetEnvironmentVariable("RETALIAN_7Z")
                  ?? Environment.GetEnvironmentVariable("PEEL_7Z"); // 兼容旧环境变量名
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;

        var names = OperatingSystem.IsWindows()
            ? new[] { "7z.exe", "7zz.exe" }
            : new[] { "7z", "7zz", "7zzs", "7za" };

        var baseDir = AppContext.BaseDirectory;
        var assetRoots = new List<string> { baseDir };
        if (OperatingSystem.IsMacOS())
        {
            // .app 标准布局：可执行文件在 Contents/MacOS，随包资源在 Contents/Resources
            assetRoots.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "Resources")));
        }
        foreach (var root in assetRoots)
        {
            foreach (var name in names)
            {
                foreach (var rel in new[] { Path.Combine("Assets", "7z", name), Path.Combine("7z", name) })
                {
                    var p = Path.Combine(root, rel);
                    if (File.Exists(p)) return p;
                }
            }
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in names)
            {
                try
                {
                    var p = Path.Combine(dir, name);
                    if (File.Exists(p)) return p;
                }
                catch
                {
                    // ignore malformed PATH entries
                }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            foreach (var pf in new[]
                     {
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     })
            {
                if (string.IsNullOrEmpty(pf)) continue;
                var p = Path.Combine(pf, "7-Zip", "7z.exe");
                if (File.Exists(p)) return p;
            }
        }
        return null;
    }

    private static string Decode(byte[] bytes)
    {
        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch
        {
            // 中文 Windows 上 7z 可能按 GBK 输出
            try { return Encoding.GetEncoding("GBK").GetString(bytes); }
            catch { return Encoding.UTF8.GetString(bytes); }
        }
    }

    private static ProcessStartInfo NewPsi(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }

    // ------------------------------------------------------------------ list
    public async Task<ArchiveInfo> ListAsync(string path, CancellationToken ct = default)
    {
        var info = new ArchiveInfo { FilePath = path };
        try { info.PhysicalSize = new FileInfo(path).Length; } catch { }
        if (Exe == null)
        {
            info.Error = "未找到 7-Zip 引擎";
            return info;
        }
        try
        {
            var psi = NewPsi(Exe, "l", "-slt", "-sccUTF-8", "-bd", path);
            using var p = Process.Start(psi)!;
            using var ms = new MemoryStream();
            await p.StandardOutput.BaseStream.CopyToAsync(ms, ct);
            await p.WaitForExitAsync(ct);
            var text = Decode(ms.ToArray());
            ParseSlt(text, info);
            if (p.ExitCode != 0 && info.Entries.Count == 0)
            {
                var low = text.ToLowerInvariant();
                info.Error = low.Contains("password") || low.Contains("encrypted")
                    ? "该压缩包已加密，需要密码"
                    : "无法读取该压缩包";
            }
        }
        catch (OperationCanceledException)
        {
            info.Error = "已取消";
        }
        catch (Exception ex)
        {
            info.Error = ex.Message;
        }
        return info;
    }

    private static void ParseSlt(string text, ArchiveInfo info)
    {
        var blocks = new List<Dictionary<string, string>>();
        var cur = new Dictionary<string, string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line))
            {
                if (cur.Count > 0)
                {
                    blocks.Add(cur);
                    cur = new Dictionary<string, string>();
                }
                continue;
            }
            int idx = line.IndexOf(" = ", StringComparison.Ordinal);
            if (idx >= 0)
            {
                cur[line[..idx].Trim()] = line[(idx + 3)..];
            }
        }
        if (cur.Count > 0) blocks.Add(cur);

        for (int i = 0; i < blocks.Count; i++)
        {
            var blk = blocks[i];
            if (!blk.TryGetValue("Path", out var p)) continue;
            if (i == 0)
            {
                info.Format = blk.GetValueOrDefault("Type", "");
                continue;
            }
            if (blk.ContainsKey("Type") && !blk.ContainsKey("Size") && !blk.ContainsKey("Attributes"))
                continue;

            var norm = p.Replace('\\', '/');
            var attrs = blk.GetValueOrDefault("Attributes", "");
            bool isDir = blk.GetValueOrDefault("Folder") == "+" || norm.EndsWith('/') || attrs.Contains('D');
            long.TryParse(blk.GetValueOrDefault("Size", "0").Trim(), out var size);
            bool enc = blk.GetValueOrDefault("Encrypted") == "+";
            info.Entries.Add(new ArchiveEntry
            {
                RelPath = norm.TrimEnd('/'),
                Size = isDir ? 0 : size,
                IsDir = isDir,
                Encrypted = enc,
            });
            if (!isDir) info.TotalSize += size;
        }
        info.HasEncrypted = info.Entries.Any(e => e.Encrypted);
    }

    // ---------------------------------------------------------------- extract
    public async Task<(bool ok, string error)> ExtractAsync(
        string path, string outdir, Action<int, string>? progress, CancellationToken ct = default)
    {
        if (Exe == null) return (false, "未找到 7-Zip 引擎");
        try { Directory.CreateDirectory(outdir); } catch (Exception ex) { return (false, ex.Message); }

        var psi = NewPsi(Exe, "x", "-y", "-bsp1", "-bso1", "-bse1", "-sccUTF-8", "-aoa",
            "-o" + outdir, path);
        Process? p = null;
        try
        {
            p = Process.Start(psi)!;
            var tail = new List<string>();
            var seg = new List<byte>(64);
            int lastPct = -1;

            void HandleSegment()
            {
                if (seg.Count == 0) return;
                var txt = Encoding.UTF8.GetString(seg.ToArray()).Trim();
                seg.Clear();
                if (txt.Length == 0) return;
                var m = PctRe.Match(txt);
                if (m.Success && m.Index <= 4)
                {
                    if (int.TryParse(m.Groups[1].Value, out var pct))
                    {
                        var rest = txt[(m.Index + m.Length)..].Trim(' ', '-');
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            progress?.Invoke(Math.Clamp(pct, 0, 100), rest);
                        }
                    }
                    return;
                }
                tail.Add(txt);
                if (tail.Count > 60) tail.RemoveAt(0);
            }

            var buf = new byte[4096];
            var stream = p.StandardOutput.BaseStream;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                int n = await stream.ReadAsync(buf, ct);
                if (n <= 0) break;
                for (int i = 0; i < n; i++)
                {
                    byte b = buf[i];
                    if (b == (byte)'\r' || b == (byte)'\n' || b == 8)
                    {
                        HandleSegment();
                    }
                    else
                    {
                        seg.Add(b);
                    }
                }
            }
            HandleSegment();
            await p.WaitForExitAsync(ct);
            if (p.ExitCode == 0)
            {
                progress?.Invoke(100, "");
                return (true, "");
            }
            var joined = string.Join("\n", tail);
            var low = joined.ToLowerInvariant();
            if (low.Contains("wrong password") || joined.Contains("密码") || low.Contains("data error in encrypted"))
                return (false, "密码不正确，或该压缩包已加密");
            if (low.Contains("unsupported method"))
                return (false, "该压缩包使用了 7-Zip 不支持的压缩方法");
            return (false, "解压失败（代码 " + p.ExitCode + "）");
        }
        catch (OperationCanceledException)
        {
            try { p?.Kill(true); } catch { }
            return (false, "已取消");
        }
        catch (Exception ex)
        {
            try { p?.Kill(true); } catch { }
            return (false, ex.Message);
        }
    }
}
