using System.IO;
using MultiStation.Ui.Desktop;

namespace MultiStation.Ui.UnitTests;

/// <summary>
/// AutoLoader config.cfg 的 hex 路径改写：相对脚本路径必须按 exe 目录解析成绝对路径，
/// 否则写进配置的地址会缺程序根目录。
/// </summary>
internal static class FlashToolConfigTests
{
    public static void Run()
    {
        var baseDir = AppContext.BaseDirectory;
        var toolName = "__cfgprobe";
        var flashDir = Path.Combine(baseDir, "Flash");
        var toolDir = Path.Combine(flashDir, toolName);
        var configDir = Path.Combine(toolDir, "Config");
        var hexDir = Path.Combine(toolDir, "FlashHex_Flib");
        var batFile = Path.Combine(flashDir, toolName + ".bat");
        var configFile = Path.Combine(configDir, "config.cfg");
        var hexFile = Path.Combine(hexDir, toolName + ".hex");
        var supplierHex = @"C:\Users\PC\Desktop\E3Flash\Flash\__cfgprobe\FlashHex_Flib\__cfgprobe.hex";

        try
        {
            Directory.CreateDirectory(configDir);
            Directory.CreateDirectory(hexDir);
            File.WriteAllText(batFile, "@echo off\r\n");
            File.WriteAllText(hexFile, string.Empty);
            File.WriteAllText(
                configFile,
                $"<AppConfigAppFilePath AppConfigAppFilePathValue=\"{supplierHex}\"/>");

            var written = FlashToolConfig.EnsureLocalHexPath($"Flash\\{toolName}.bat");
            var text = File.ReadAllText(configFile);

            Program.Check("FC-01", written is not null && Path.IsPathRooted(written) && written == hexFile,
                $"written={written}");
            Program.Check("FC-02", text.Contains(hexFile, StringComparison.OrdinalIgnoreCase)
                    && !text.Contains(supplierHex, StringComparison.OrdinalIgnoreCase),
                $"config={text.Trim()}");
            Program.Check("FC-03", Path.IsPathRooted(hexFile) && hexFile.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase),
                $"hex={hexFile}");
        }
        finally
        {
            try
            {
                if (Directory.Exists(flashDir))
                {
                    Directory.Delete(flashDir, recursive: true);
                }
            }
            catch (IOException)
            {
                // 清理失败不影响测试结论
            }
        }
    }
}
