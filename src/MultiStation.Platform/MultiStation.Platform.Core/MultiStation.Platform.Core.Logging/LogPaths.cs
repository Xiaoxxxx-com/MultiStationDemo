namespace MultiStation.Platform.Core.Logging;

/// <summary>
/// 日志目录解析：统一使用 AppLogPaths（解决方案根下的 Log），
/// 避免日志散落在本地应用数据目录，便于现场打包与排查。
/// </summary>
public static class LogPaths
{
    /// <summary>解析并创建可写的日志目录。</summary>
    public static string ResolveLogDirectory() => AppLogPaths.Root;
}
