using System.IO;

namespace MultiStation.Platform.Core.Production;

/// <summary>
/// 软件配置根目录：优先使用解决方案根下的 SWConfig（如桌面 MultiStationDemo\SWConfig），
/// 找不到解决方案目录时退回本地应用数据目录，保证便携部署与单元测试可用。
/// </summary>
public static class AppConfigPaths
{
    /// <summary>配置文件夹名称。</summary>
    public const string FolderName = "SWConfig";

    private const string SolutionFileName = "MultiStationDemo.sln";

    private static string? _root;
    private static string? _workspaceRoot;

    /// <summary>配置根目录；首次访问时自动创建，并把旧版 LocalAppData 配置迁移进来。</summary>
    public static string Root => _root ??= ResolveRoot();

    /// <summary>解决方案根目录（如桌面 MultiStationDemo）；找不到时为 null，供日志等其它目录复用。</summary>
    public static string? WorkspaceRoot => _workspaceRoot ??= FindWorkspaceRoot();

    private static string ResolveRoot()
    {
        var legacy = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MultiStationDemo");
        // 便携包：程序目录已带 SWConfig 时优先使用，整个文件夹可任意移动
        var portable = Path.Combine(AppContext.BaseDirectory, FolderName);
        var workspace = WorkspaceRoot;
        var root = Directory.Exists(portable)
            ? portable
            : workspace is not null
                ? Path.Combine(workspace, FolderName)
                : TryCreateDirectory(portable) ? portable : legacy;

        TryCreateDirectory(root);

        MigrateLegacy(legacy, root);
        return root;
    }

    /// <summary>尝试创建目录；成功返回 true，失败（权限/占用）返回 false。</summary>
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

    /// <summary>从程序目录向上查找解决方案文件，发布目录同样能定位到 MultiStationDemo。</summary>
    private static string? FindWorkspaceRoot()
    {
        try
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 目录不可访问时退回本地应用数据目录
        }

        return null;
    }

    /// <summary>把旧版配置（models.json、统计、站名等）搬到新目录；日志与授权文件保持原位置。</summary>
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

        string[] skipped = ["logs", "security"];
        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(source, file);
                var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                if (skipped.Contains(first, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                var target = Path.Combine(destination, relative);
                if (File.Exists(target))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // 源文件被占用时保留副本，不影响新目录使用
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 迁移失败不影响程序启动
        }
    }
}
