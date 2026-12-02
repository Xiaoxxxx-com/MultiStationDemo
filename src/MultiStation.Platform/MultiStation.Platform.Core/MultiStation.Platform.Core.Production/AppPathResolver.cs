using System.IO;

namespace MultiStation.Platform.Core.Production;

/// <summary>
/// 便携路径解析：相对路径一律相对「程序根目录」解释，并允许从程序目录逐级向上查找，
/// 使开发目录（bin\Debug）与发布目录（publish\MultiStation）共用同一份 models.json。
/// </summary>
public static class AppPathResolver
{
    /// <summary>解析文件路径：绝对路径原样返回；相对路径向上查找命中即返回，未命中时返回程序目录下的约定位置。</summary>
    public static string ResolveFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        if (Path.IsPathRooted(path))
        {
            return path;
        }

        var probe = new DirectoryInfo(AppContext.BaseDirectory);
        while (probe is not null)
        {
            var candidate = Path.GetFullPath(Path.Combine(probe.FullName, path));
            if (File.Exists(candidate))
            {
                return candidate;
            }

            probe = probe.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }

    /// <summary>解析目录路径，规则与 <see cref="ResolveFile"/> 一致。</summary>
    public static string ResolveDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        if (Path.IsPathRooted(path))
        {
            return path;
        }

        var probe = new DirectoryInfo(AppContext.BaseDirectory);
        while (probe is not null)
        {
            var candidate = Path.GetFullPath(Path.Combine(probe.FullName, path));
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            probe = probe.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }
}
