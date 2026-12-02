using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

/// <summary>烧录报告中的单个步骤。</summary>
public sealed record FlashReportStep(
    string Number,
    string Code,
    string Project,
    string Result,
    string Measured,
    string Duration,
    string Time,
    string Remark);

/// <summary>生成烧录报告所需的现场数据。</summary>
public sealed record FlashReportInfo(
    string Model,
    string Sn,
    string CarrierId,
    string ShellCode,
    string Recipe,
    DateTime StartedAt,
    DateTime FinishedAt,
    string Verdict,
    int PassCount,
    int NgCount,
    IReadOnlyList<FlashReportStep> Steps);

/// <summary>
/// 烧录报告规则：目录与文件名支持占位符，按基础信息与结果生成 CSV 报告；
/// 报告按天落在 yyyyMMdd 子文件夹，默认一天一个文件夹、一个 SN 一个文件。
/// 占位符：{Model} {SN} {CarrierID} {ShellCode} {Recipe} {Verdict}
/// {Date} {Time} {DateTime}，也可写 {Date:yyyy-MM-dd} 这类自定义格式。
/// </summary>
public static class FlashReport
{
    public const string DefaultFileNamePattern = "{Model}_{ShellCode}_{Verdict}.csv";

    /// <summary>CSV 使用带 BOM 的 UTF-8，保证 Excel 直接打开中文不乱码。</summary>
    private static readonly Encoding CsvEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    private static readonly Regex TimeFormatToken = new(
        @"\{(Date|Time|DateTime):([^}]+)\}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsEnabled(string? directory) => !string.IsNullOrWhiteSpace(directory);

    /// <summary>按规则写出报告，返回完整路径；目录为空时返回 null。</summary>
    public static string? Write(FlashReportInfo info, string? directoryTemplate, string? fileNamePattern)
    {
        if (!IsEnabled(directoryTemplate))
        {
            return null;
        }

        var now = info.FinishedAt;
        var directory = ExpandTokens(directoryTemplate!.Trim(), info, now);
        var pattern = string.IsNullOrWhiteSpace(fileNamePattern)
            ? DefaultFileNamePattern
            : fileNamePattern.Trim();
        var fileName = SanitizeFileName(ExpandTokens(pattern, info, now));

        // 按时间分类：报告目录下自动建 yyyyMMdd 子文件夹，一个 SN 一个报告
        var dayDirectory = Path.Combine(directory, now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dayDirectory);
        var path = Path.Combine(dayDirectory, fileName);
        path = EnsureUniquePath(path);
        File.WriteAllText(path, BuildContent(info), CsvEncoding);
        return path;
    }

    /// <summary>同一天内同名报告已存在时追加 _2/_3…，避免同件重刷把历史报告覆盖掉。</summary>
    private static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var index = 2; index < 1000; index++)
        {
            var candidate = Path.Combine(directory, $"{stem}_{index}{extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        return path;
    }

    /// <summary>展开占位符；时间格式非法时抛出 FormatException。</summary>
    public static string ExpandTokens(string template, FlashReportInfo info, DateTime now)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        var text = template
            .Replace("{Model}", info.Model, StringComparison.OrdinalIgnoreCase)
            .Replace("{SN}", info.Sn, StringComparison.OrdinalIgnoreCase)
            .Replace("{CarrierID}", info.CarrierId, StringComparison.OrdinalIgnoreCase)
            .Replace("{ShellCode}", info.ShellCode, StringComparison.OrdinalIgnoreCase)
            .Replace("{Recipe}", info.Recipe, StringComparison.OrdinalIgnoreCase)
            .Replace("{Verdict}", info.Verdict, StringComparison.OrdinalIgnoreCase)
            .Replace("{Date}", now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{Time}", now.ToString("HHmmss", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{DateTime}", now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

        return TimeFormatToken.Replace(text, match =>
        {
            var format = match.Groups[2].Value;
            try
            {
                return now.ToString(format, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                throw new FormatException($"时间格式无效：{{{match.Groups[1].Value}:{format}}}");
            }
        });
    }

    /// <summary>把文件名中的非法字符替换为下划线。</summary>
    public static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        var result = builder.ToString().Trim();
        return result.Length == 0 ? "report.csv" : result;
    }

    /// <summary>生成 CSV 报告正文（CRLF 换行，Excel 可直接打开）。</summary>
    public static string BuildContent(FlashReportInfo info)
    {
        var started = info.StartedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var finished = info.FinishedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var seconds = (info.FinishedAt - info.StartedAt).TotalSeconds.ToString("F1", CultureInfo.InvariantCulture);
        var pass = info.PassCount.ToString(CultureInfo.InvariantCulture);
        var ng = info.NgCount.ToString(CultureInfo.InvariantCulture);

        var builder = new StringBuilder();
        builder.Append(Loc.T("多工位测试上位机") + "," + Loc.T("烧录报告") + "\r\n");
        AppendRow(builder, Loc.T("机种"), info.Model);
        AppendRow(builder, "SN", Display(info.Sn));
        AppendRow(builder, "CarrierID", Display(info.CarrierId));
        AppendRow(builder, Loc.T("壳体码"), Display(info.ShellCode));
        AppendRow(builder, Loc.T("配方"), Display(info.Recipe));
        AppendRow(builder, Loc.T("开始时间"), started);
        AppendRow(builder, Loc.T("结束时间"), finished);
        AppendRow(builder, Loc.T("耗时(秒)"), seconds);
        AppendRow(builder, Loc.T("判定"), Loc.T(info.Verdict));
        AppendRow(builder, Loc.T("通过"), pass);
        AppendRow(builder, Loc.T("不良"), ng);
        builder.Append("\r\n");
        builder.Append(string.Join(
            ",",
            Loc.T("序号"),
            Loc.T("编号"),
            Loc.T("烧录步骤"),
            Loc.T("结果"),
            Loc.T("实测值"),
            Loc.T("耗时(s)"),
            Loc.T("时间"),
            Loc.T("备注")) + "\r\n");
        foreach (var step in info.Steps)
        {
            builder.Append(string.Join(',',
                Escape(step.Number),
                Escape(step.Code),
                Escape(step.Project),
                Escape(step.Result),
                Escape(Display(step.Measured)),
                Escape(step.Duration),
                Escape(step.Time),
                Escape(step.Remark)));
            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    private static void AppendRow(StringBuilder builder, string key, string value) =>
        builder.Append(Escape(key)).Append(',').Append(Escape(value)).Append("\r\n");

    /// <summary>按 CSV 规则转义：含逗号、引号或换行时整体加引号，内部引号翻倍。</summary>
    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.AsSpan().IndexOfAny(",\"\r\n") >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }

    private static string Display(string value) => string.IsNullOrWhiteSpace(value) ? "-" : value;
}
