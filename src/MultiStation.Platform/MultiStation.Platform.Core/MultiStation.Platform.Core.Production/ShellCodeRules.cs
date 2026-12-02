using System.IO;
using System.Text.Json;

namespace MultiStation.Platform.Core.Production;

/// <summary>壳体码规则中的一条：固定位置的标识内容 → 自动切换到的机种（配方）名称。</summary>
public sealed record ShellCodeRule
{
    /// <summary>标识内容，长度需与规则的标识长度一致。</summary>
    public string Segment { get; init; } = string.Empty;

    /// <summary>命中的机种（配方）名称，如 NP12。</summary>
    public string RecipeName { get; init; } = string.Empty;
}

/// <summary>
/// 壳体码识别规则：按固定位置截取壳体码的标识段，与规则表比对后决定切换到哪个烧录配方。
/// 规则保存在 SWConfig\shell-code-rules.json，可在「机种切换」窗口中修改。
/// </summary>
public sealed record ShellCodeRules
{
    public const string FileName = "shell-code-rules.json";

    /// <summary>默认起始位置（第 11 位，从 1 计）。</summary>
    public const int DefaultSegmentStart = 11;

    /// <summary>默认标识段长度（第 11~18 位，共 8 位）。</summary>
    public const int DefaultSegmentLength = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private static ShellCodeRules? _cached;
    private static DateTime _cachedStamp;

    /// <summary>标识段起始位置（第几位开始，从 1 计），默认第 11 位。</summary>
    public int SegmentStart { get; init; } = DefaultSegmentStart;

    /// <summary>标识段长度（截取的字符数），默认 8 位。</summary>
    public int SegmentLength { get; init; } = DefaultSegmentLength;

    /// <summary>标识内容 → 机种名称的映射表。</summary>
    public List<ShellCodeRule> Rules { get; init; } = CreateDefaultRules();

    public static string FilePath => Path.Combine(AppConfigPaths.Root, FileName);

    /// <summary>默认规则：TEG91011 → NP12，TEG17711 → NP13（壳体码第 11~18 位）。</summary>
    public static List<ShellCodeRule> CreateDefaultRules() =>
    [
        new ShellCodeRule { Segment = "TEG91011", RecipeName = "NP12" },
        new ShellCodeRule { Segment = "TEG17711", RecipeName = "NP13" },
    ];

    /// <summary>当前生效的规则：配置文件修改后自动重新加载，文件缺失时使用默认规则。</summary>
    public static ShellCodeRules Current
    {
        get
        {
            var stamp = FileStamp();
            if (_cached is null || stamp != _cachedStamp)
            {
                _cached = Load();
                _cachedStamp = stamp;
            }

            return _cached;
        }
    }

    /// <summary>规则保存后调用，使下次解析立即使用新规则。</summary>
    public static void Reload() => _cached = null;

    /// <summary>读取规则；文件缺失或损坏时返回默认规则。</summary>
    public static ShellCodeRules Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var rules = JsonSerializer.Deserialize<ShellCodeRules>(File.ReadAllText(FilePath), JsonOptions);
                if (rules is not null)
                {
                    // 手工编辑配置文件时可能把映射表写成 null
                    return rules.Rules is null ? rules with { Rules = [] } : rules;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 配置损坏时退回默认规则，避免影响扫码切换
        }

        return new ShellCodeRules();
    }

    /// <summary>把规则写入 SWConfig\shell-code-rules.json。</summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
        Reload();
    }

    /// <summary>返回壳体码对应的配方名称；壳体码为空、长度不足或标识段未命中时返回 null。</summary>
    public string? Resolve(string? shellCode)
    {
        if (string.IsNullOrWhiteSpace(shellCode))
        {
            return null;
        }

        var code = shellCode.Trim();
        var start = Math.Max(1, SegmentStart) - 1;
        var length = Math.Max(1, SegmentLength);
        if (code.Length < start + length)
        {
            return null;
        }

        var segment = code.Substring(start, length);
        foreach (var rule in Rules)
        {
            var recipeName = rule.RecipeName?.Trim();
            if (string.IsNullOrEmpty(recipeName))
            {
                continue;
            }

            if (segment.Equals(rule.Segment?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return recipeName;
            }
        }

        return null;
    }

    private static DateTime FileStamp()
    {
        try
        {
            return File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : DateTime.MinValue;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return DateTime.MinValue;
        }
    }
}
