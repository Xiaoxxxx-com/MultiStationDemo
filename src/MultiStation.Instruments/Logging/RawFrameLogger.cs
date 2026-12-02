using System.Globalization;
using System.IO;
using System.Text;

namespace MultiStation.Instruments.Logging;

/// <summary>
/// 原始 CAN 报文记录：按天建文件夹 Log\raw\yyyyMMdd，按「型号_壳体码」写，
/// 测试结束后改名为「型号_壳体码_烧录结果.log」，每行包含时间、方向、设备/通道、帧类型、CAN ID、长度与数据字节。
/// 记录失败不会影响测试流程。
/// </summary>
public static class RawFrameLogger
{
    private static readonly object Gate = new();
    private static string? _directory;
    private static StreamWriter? _writer;
    private static string? _fileKey;
    private static string? _sessionName;
    private static string? _modelName;
    private static string? _shellCode;
    private static volatile bool _enabled;

    /// <summary>是否记录原始报文；关闭时不产生任何文件写入。</summary>
    public static bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>当前日志文件路径；尚未写入时为 null。</summary>
    public static string? CurrentFile { get; private set; }

    /// <summary>
    /// 按 SN 切换报文文件：同一天写入 Log\raw\yyyyMMdd\raw-{SN}.log，一个 SN 一个文件；
    /// 传入空值表示不区分 SN，退回按天的 raw-yyyyMMdd.log。
    /// </summary>
    public static void BeginSession(string? sessionName)
    {
        var name = Sanitize(sessionName);
        lock (Gate)
        {
            if (string.Equals(_sessionName, name, StringComparison.Ordinal))
            {
                return;
            }

            _sessionName = name;
            _writer?.Dispose();
            _writer = null;
            _fileKey = null;
        }
    }

    /// <summary>写入分隔标记，用于区分测试会话边界。</summary>
    public static void Mark(string text)
    {
        WriteLine($"===== {Timestamp()} {text} =====");
    }

    /// <summary>
    /// 按「型号 + 壳体码」切换报文文件（结果出来后再用 <see cref="FinishSession"/> 补上判定）。
    /// 同一天同一型号/壳体码写入同一个文件，便于连续追溯。
    /// </summary>
    public static void BeginUnit(string? modelName, string? shellCode)
    {
        var model = Sanitize(modelName);
        var shell = Sanitize(shellCode);
        var name = string.Join('_', new[] { model, shell }.Where(part => part.Length > 0));
        lock (Gate)
        {
            _modelName = model;
            _shellCode = shell;
            if (string.Equals(_sessionName, name, StringComparison.Ordinal))
            {
                return;
            }

            _sessionName = name;
            _writer?.Dispose();
            _writer = null;
            _fileKey = null;
        }
    }

    /// <summary>
    /// 测试结束后把当前报文文件改名为「型号_壳体码_烧录结果.log」；
    /// 目标文件已存在时自动追加 _2、_3，避免覆盖历史记录。
    /// </summary>
    public static void FinishSession(string? verdict)
    {
        lock (Gate)
        {
            try
            {
                if (_writer is null || CurrentFile is null)
                {
                    return;
                }

                var directory = Path.GetDirectoryName(CurrentFile);
                if (string.IsNullOrEmpty(directory))
                {
                    return;
                }

                var result = Sanitize(verdict);
                var stem = string.Join('_', new[] { _modelName, _shellCode, result }
                    .Where(part => !string.IsNullOrEmpty(part)));
                if (stem.Length == 0)
                {
                    return;
                }

                var target = UniquePath(Path.Combine(directory, stem + ".log"));
                _writer.Dispose();
                _writer = null;
                if (!string.Equals(target, CurrentFile, StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(CurrentFile, target, overwrite: false);
                }

                CurrentFile = target;
                _fileKey = null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // 改名失败不能影响测试，保留原名即可
            }
        }
    }

    private static string UniquePath(string path)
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

    /// <summary>记录一帧原始 CAN / CAN FD 报文。</summary>
    public static void Write(
        bool received,
        int deviceIndex,
        int channelIndex,
        CanFrame frame,
        bool canFd)
    {
        if (!_enabled)
        {
            return;
        }

        var direction = received ? "RX" : "TX";
        var id = frame.ExtendedId
            ? $"0x{frame.Id:X8}"
            : $"0x{frame.Id:X3}";
        var data = string.Join(' ', frame.Data.Select(value => value.ToString("X2", CultureInfo.InvariantCulture)));
        WriteLine(
            $"{Timestamp()} {direction} DEV{deviceIndex} CH{channelIndex} " +
            $"{(canFd ? "FD" : "CAN")} {id} [{frame.Data.Length}] {data}");
    }

    private static void WriteLine(string line)
    {
        if (!_enabled)
        {
            return;
        }

        lock (Gate)
        {
            try
            {
                var today = DateOnly.FromDateTime(DateTime.Now);
                var key = $"{today:yyyyMMdd}|{_sessionName}";
                if (_writer is null || !string.Equals(_fileKey, key, StringComparison.Ordinal))
                {
                    OpenFile(today);
                }

                _writer?.WriteLine(line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 写日志失败不能中断测试
                _writer = null;
            }
        }
    }

    private static void OpenFile(DateOnly today)
    {
        _writer?.Dispose();
        _writer = null;
        _directory ??= ResolveDirectory();
        // 一天一个文件夹；有 SN 时一个 SN 一个报文文件
        var dayDirectory = Path.Combine(_directory, today.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dayDirectory);
        var fileName = string.IsNullOrEmpty(_sessionName)
            ? $"raw-{today:yyyyMMdd}.log"
            : $"raw-{_sessionName}.log";
        var path = Path.Combine(dayDirectory, fileName);
        _writer = new StreamWriter(path, append: true) { AutoFlush = true };
        _fileKey = $"{today:yyyyMMdd}|{_sessionName}";
        CurrentFile = path;
    }

    /// <summary>SN 作为文件名：非法字符替换为下划线，"-" 视为未指定。</summary>
    private static string Sanitize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == "-")
        {
            return string.Empty;
        }

        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder();
        foreach (var character in name.Trim())
        {
            builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
        }

        return builder.ToString();
    }

    private static string ResolveDirectory()
    {
        // 与其它日志一起放在解决方案根下的 Log\raw
        var directory = MultiStation.Platform.Core.Logging.AppLogPaths.RawDirectory;
        try
        {
            Directory.CreateDirectory(directory);
            return directory;
        }
        catch (Exception)
        {
            return Path.Combine(Path.GetTempPath(), "MultiStationDemo", "logs", "raw");
        }
    }

    private static string Timestamp() =>
        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
}
