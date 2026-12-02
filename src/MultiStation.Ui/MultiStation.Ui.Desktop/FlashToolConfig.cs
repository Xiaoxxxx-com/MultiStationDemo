using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MultiStation.Platform.Core.Execution;

namespace MultiStation.Ui.Desktop;

/// <summary>
/// AutoLoader 的 Config\config.cfg 里写死了供应商开发机的 hex 绝对路径
/// （C:\Users\PC\Desktop\E3Flash\...），换机器后会去读不存在的目录或读桌面上的旧工程。
/// 启动批处理前按「当前程序目录」把它改写成本机 hex。
/// </summary>
public static partial class FlashToolConfig
{
    [GeneratedRegex("(AppConfigAppFilePathValue\\s*=\\s*\")([^\"]*)(\")")]
    private static partial Regex HexPathAttribute();

    /// <summary>
    /// 按 bat 位置定位工具目录（Flash\NP12.bat → Flash\NP12）并改写 config.cfg 的 hex 路径；
    /// 返回写入的新路径，无需改动或改动失败时返回 null。
    /// </summary>
    public static string? EnsureLocalHexPath(string batFile)
    {
        try
        {
            // 脚本路径是相对程序目录配置的（Flash\NP12.bat），必须先解析成绝对路径，
            // 否则工具目录会缺 exe 根目录，写进 config.cfg 的 hex 也会是相对路径。
            var resolvedBat = BatRunner.ResolvePath(batFile);
            if (string.IsNullOrWhiteSpace(resolvedBat))
            {
                return null;
            }

            var batDirectory = Path.GetDirectoryName(resolvedBat);
            if (string.IsNullOrWhiteSpace(batDirectory))
            {
                return null;
            }

            var toolDirectory = Path.Combine(batDirectory, Path.GetFileNameWithoutExtension(batFile));
            var configFile = Path.Combine(toolDirectory, "Config", "config.cfg");
            if (!File.Exists(configFile))
            {
                return null;
            }

            var hexFile = FindHex(toolDirectory);
            if (hexFile is null)
            {
                return null;
            }

            var text = File.ReadAllText(configFile);
            var current = HexPathAttribute().Match(text);
            if (!current.Success
                || string.Equals(current.Groups[2].Value, hexFile, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var updated = HexPathAttribute().Replace(
                text,
                match => match.Groups[1].Value + hexFile.Replace("&", "&amp;") + match.Groups[3].Value,
                1);
            File.WriteAllText(configFile, updated, new UTF8Encoding(false));
            return hexFile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>优先取与工具目录同名的 hex，否则取目录里唯一的 hex。</summary>
    private static string? FindHex(string toolDirectory)
    {
        var hexDirectory = Path.Combine(toolDirectory, "FlashHex_Flib");
        if (!Directory.Exists(hexDirectory))
        {
            return null;
        }

        var preferred = Path.Combine(hexDirectory, Path.GetFileName(toolDirectory) + ".hex");
        if (File.Exists(preferred))
        {
            return preferred;
        }

        var candidates = Directory.GetFiles(hexDirectory, "*.hex");
        return candidates.Length == 1 ? candidates[0] : null;
    }
}
