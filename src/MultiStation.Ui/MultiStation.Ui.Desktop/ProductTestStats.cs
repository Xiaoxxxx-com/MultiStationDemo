using System.IO;
using System.Text.Json;

namespace MultiStation.Ui.Desktop;

/// <summary>单种产品的累计测试数据。</summary>
public sealed record ProductTestCount
{
    public int Pass { get; init; }

    public int Ng { get; init; }

    public int Total => Pass + Ng;
}

/// <summary>
/// 两产品累计测试数据：保存在 test-stats.json，关闭程序后仍保留；
/// 供「测试结果」下方的两产品统计区读取与重置。
/// </summary>
public sealed class ProductTestStats
{
    public const string FileName = "test-stats.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;

    public ProductTestStats(string? directory = null)
    {
        _filePath = Path.Combine(
            directory ?? MultiStation.Platform.Core.Production.AppConfigPaths.Root,
            FileName);
    }

    /// <summary>按配方名（NP12 / NP13）保存的累计 PASS / NG。</summary>
    public Dictionary<string, ProductTestCount> Products { get; init; } = new();

    public string FilePath => _filePath;

    /// <summary>读取指定配方的累计数据；没有记录时返回 0/0。</summary>
    public ProductTestCount Get(string recipeName)
    {
        foreach (var (name, count) in Products)
        {
            if (name.Equals(recipeName, StringComparison.OrdinalIgnoreCase))
            {
                return count;
            }
        }

        return new ProductTestCount();
    }

    /// <summary>累加指定配方的 PASS / NG。</summary>
    public void Add(string recipeName, int pass, int ng)
    {
        var current = Get(recipeName);
        Products[recipeName] = new ProductTestCount
        {
            Pass = current.Pass + pass,
            Ng = current.Ng + ng,
        };
    }

    /// <summary>清零所有产品的累计数据。</summary>
    public void Reset() => Products.Clear();

    /// <summary>从磁盘读取；文件缺失或损坏时返回空统计。</summary>
    public static ProductTestStats Load(string? directory = null)
    {
        var stats = new ProductTestStats(directory);
        try
        {
            if (File.Exists(stats._filePath))
            {
                // 反序列化会使用默认目录构造，这里按传入目录重建，保证后续 Save 写回同一个文件
                var loaded = JsonSerializer.Deserialize<StatsFile>(
                    File.ReadAllText(stats._filePath), JsonOptions);
                return new ProductTestStats(directory)
                {
                    Products = loaded?.Products ?? new Dictionary<string, ProductTestCount>(),
                };
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // 统计文件损坏时从零开始，不影响测试
        }

        return stats;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(
                _filePath,
                JsonSerializer.Serialize(new StatsFile { Products = Products }, JsonOptions));
        }
        catch (IOException)
        {
            // 保存失败时不影响本次统计显示
        }
    }

    /// <summary>磁盘格式：只保存产品计数，不包含文件路径等运行时信息。</summary>
    private sealed class StatsFile
    {
        public Dictionary<string, ProductTestCount>? Products { get; init; }
    }
}
