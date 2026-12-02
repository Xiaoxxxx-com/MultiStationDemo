using System.IO;
using System.Text.Json;

namespace MultiStation.Ui.Desktop;

/// <summary>测试运行选项的本地记忆：NG 后是停止还是继续执行后续步骤。</summary>
public sealed record TestRunOptions
{
    private static string FilePath => Path.Combine(
        MultiStation.Platform.Core.Production.AppConfigPaths.Root,
        "test-run.json");

    /// <summary>true=NG 后停止（默认，保持原有行为）；false=NG 后继续执行后续步骤。</summary>
    public bool StopOnNg { get; init; } = true;

    /// <summary>是否把 CAN 原始报文记录到 Log\raw 下（默认开启）。</summary>
    public bool LogRawFrames { get; init; } = true;

    /// <summary>是否用 CH2/CH3 模拟主 ECU 与 CCU，供 CH0/CH1 上的测试上位机跑通 UDS 流程。</summary>
    public bool SimulateSlave { get; init; }

    /// <summary>启动前是否校验壳体码与当前机种一致（防错，默认开启）。</summary>
    public bool ShellCodePokaYoke { get; init; } = true;

    /// <summary>上次使用的烧录配方名（NP12 / NP13）；为空时按当前机种选择。</summary>
    public string? RecipeName { get; init; }

    /// <summary>烧录流程表中被隐藏的列标题；为空表示全部显示。</summary>
    public List<string>? HiddenStepColumns { get; init; }

    public static TestRunOptions Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<TestRunOptions>(File.ReadAllText(FilePath))
                    ?? new TestRunOptions()
                : new TestRunOptions();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return new TestRunOptions();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (IOException)
        {
            // 保存失败时不影响本次设置生效
        }
    }
}
