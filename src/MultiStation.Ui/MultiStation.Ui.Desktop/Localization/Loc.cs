using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MultiStation.Ui.Desktop.Localization;

/// <summary>界面语言：中文 / 泰语 / 英语。</summary>
public enum UiLanguage
{
    Zh,
    Th,
    En,
}

/// <summary>
/// 三语切换服务：以中文原文为键查表（泰语/英语），中文直接返回原文。
/// XAML 静态文案用 DynamicResource（键见 LocKeys），代码里用 <see cref="T(string)"/> / <see cref="F(string, object?[])"/>。
/// 语言选择保存在 SWConfig\ui-language.txt，重启后自动恢复。
/// </summary>
public static class Loc
{
    private const string FileName = "ui-language.txt";

    private static UiLanguage _language = LoadLanguage();

    /// <summary>语言切换后触发，供代码设置过文案的界面重新刷新。</summary>
    public static event EventHandler? LanguageChanged;

    /// <summary>当前语言。</summary>
    public static UiLanguage Current => _language;

    /// <summary>当前语言代码：zh / th / en。</summary>
    public static string CurrentCode => ToCode(_language);

    /// <summary>把当前语言写入应用资源，XAML 里的 DynamicResource 会自动整屏刷新。</summary>
    public static void ApplyResources()
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        foreach (var pair in LocTable.XamlKeys)
        {
            resources[pair.Value] = Translate(pair.Key);
        }
    }

    /// <summary>取中文原文在当前语言下的译文；无译文时回退中文。</summary>
    public static string T(string source) => Translate(source);

    /// <summary>取译文并按 string.Format 填充参数，用于带占位符的提示。</summary>
    public static string F(string source, params object?[] args)
    {
        var format = Translate(source);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    /// <summary>把已翻译的文本反查回中文原文；列头等需要稳定键的场景用它做持久化。</summary>
    public static string ToSource(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        foreach (var pair in LocTable.Th)
        {
            if (pair.Value == text)
            {
                return pair.Key;
            }
        }

        foreach (var pair in LocTable.En)
        {
            if (pair.Value == text)
            {
                return pair.Key;
            }
        }

        return text;
    }

    internal static string Translate(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return source;
        }

        return _language switch
        {
            UiLanguage.Th => LocTable.Th.TryGetValue(source, out var th) ? th : source,
            UiLanguage.En => LocTable.En.TryGetValue(source, out var en) ? en : source,
            _ => source,
        };
    }

    /// <summary>切换语言并持久化；同一语言重复设置不触发刷新。</summary>
    public static void SetLanguage(UiLanguage language)
    {
        if (_language == language)
        {
            return;
        }

        _language = language;
        SaveLanguage(language);
        ApplyResources();
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>按代码切换语言，未知代码忽略。</summary>
    public static void SetLanguage(string? code)
    {
        if (TryParse(code, out var language))
        {
            SetLanguage(language);
        }
    }

    /// <summary>翻译数据表格的列头（DataGridColumn 不在可视树里，无法使用 DynamicResource）。</summary>
    public static void LocalizeGridHeaders(DataGrid grid)
    {
        foreach (var column in grid.Columns)
        {
            var header = column.Header?.ToString();
            if (!string.IsNullOrWhiteSpace(header))
            {
                column.Header = Translate(ToSource(header));
            }
        }
    }

    /// <summary>翻译菜单项标题（含子菜单），切换语言后再次调用即可刷新。</summary>
    public static void LocalizeMenuItems(ItemsControl menu)
    {
        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            item.Header = Translate(ToSource(item.Header?.ToString()));
            LocalizeMenuItems(item);
        }
    }

    /// <summary>语言在下拉框中的显示名（固定用各自母语，便于识别）。</summary>
    public static string DisplayName(UiLanguage language) => language switch
    {
        UiLanguage.Th => "ไทย",
        UiLanguage.En => "English",
        _ => "中文",
    };

    public static string ToCode(UiLanguage language) => language switch
    {
        UiLanguage.Th => "th",
        UiLanguage.En => "en",
        _ => "zh",
    };

    private static bool TryParse(string? code, out UiLanguage language)
    {
        switch (code?.Trim().ToLowerInvariant())
        {
            case "th":
                language = UiLanguage.Th;
                return true;
            case "en":
                language = UiLanguage.En;
                return true;
            case "zh":
                language = UiLanguage.Zh;
                return true;
            default:
                language = UiLanguage.Zh;
                return false;
        }
    }

    private static string FilePath => Path.Combine(
        MultiStation.Platform.Core.Production.AppConfigPaths.Root,
        FileName);

    private static UiLanguage LoadLanguage()
    {
        try
        {
            return File.Exists(FilePath) && TryParse(File.ReadAllText(FilePath), out var language)
                ? language
                : UiLanguage.Zh;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UiLanguage.Zh;
        }
    }

    private static void SaveLanguage(UiLanguage language)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, ToCode(language));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 保存失败不影响本次切换生效
        }
    }
}
