using System.IO;
using System.Security.Cryptography;
using MultiStation.Platform.Core.Production;

namespace MultiStation.Platform.Core.Logging;

/// <summary>
/// 日志根目录：优先使用解决方案根下的 Log（如桌面 MultiStationDemo\Log），
/// 非源码部署时用程序目录下的 Log，不可写时退回本地应用数据目录。
/// 首次访问会把旧版 LocalAppData\MultiStationDemo\logs 迁移进来。
/// </summary>
public static class AppLogPaths
{
    /// <summary>日志文件夹名称。</summary>
    public const string FolderName = "Log";

    private static string? _root;

    /// <summary>日志根目录；首次访问时自动创建并迁移旧日志。</summary>
    public static string Root => _root ??= ResolveRoot();

    /// <summary>CAN 原始报文目录：Log\raw。</summary>
    public static string RawDirectory => Path.Combine(Root, "raw");

    private static string ResolveRoot()
    {
        var legacy = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MultiStationDemo",
            "logs");
        // 便携包：程序目录已带 Log 时优先使用，日志随整个文件夹移动
        var portable = Path.Combine(AppContext.BaseDirectory, FolderName);
        var workspace = AppConfigPaths.WorkspaceRoot;
        var root = Directory.Exists(portable)
            ? portable
            : workspace is not null
                ? Path.Combine(workspace, FolderName)
                : TryCreateDirectory(portable) ? portable : legacy;

        TryCreateDirectory(root);
        MigrateLegacy(legacy, root);
        return root;
    }

    /// <summary>尝试创建目录；成功返回 true。</summary>
    private static bool TryCreateDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>把旧版日志目录的文件迁到新目录，保留 raw\日期 等子目录结构。</summary>
    private static void MigrateLegacy(string source, string destination)
    {
        if (string.IsNullOrWhiteSpace(source)
            || string.Equals(
                Path.GetFullPath(source),
                Path.GetFullPath(destination),
                StringComparison.OrdinalIgnoreCase)
            || !Directory.Exists(source))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, file);
                var target = Path.Combine(destination, relative);
                if (File.Exists(target))
                {
                    if (FilesAreSame(file, target))
                    {
                        // 内容一致的重复日志直接清理旧文件
                        TryDelete(file);
                    }
                    else
                    {
                        // 同名但内容不同：另存为 -legacy，保证旧日志也进入 Log
                        var legacyTarget = Path.Combine(
                            Path.GetDirectoryName(target)!,
                            Path.GetFileNameWithoutExtension(target) + "-legacy" + Path.GetExtension(target));
                        if (!File.Exists(legacyTarget))
                        {
                            File.Copy(file, legacyTarget);
                        }

                        TryDelete(file);
                    }

                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
                TryDelete(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 迁移失败不影响程序启动
        }
    }

    /// <summary>比较两个文件内容是否完全一致（大小不同直接判定不一致）。</summary>
    private static bool FilesAreSame(string first, string second)
    {
        try
        {
            if (new FileInfo(first).Length != new FileInfo(second).Length)
            {
                return false;
            }

            using var firstStream = File.OpenRead(first);
            using var secondStream = File.OpenRead(second);
            return SHA256.HashData(firstStream).AsSpan()
                .SequenceEqual(SHA256.HashData(secondStream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 文件被占用时保留原文件，不影响新目录使用
        }
    }
}
