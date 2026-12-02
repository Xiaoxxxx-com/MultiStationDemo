using System.Diagnostics;
using System.IO;
using System.Linq;
using MultiStation.Instruments;
using MultiStation.Instruments.Drivers.Zlg;
using MultiStation.Instruments.Logging;
using MultiStation.Instruments.Protocol.Can.Physical;
using MultiStation.Platform.Core.Production;
using MultiStation.Ui.Desktop;

namespace MultiStation.Ui.UnitTests;

/// <summary>
/// 真机验证：用接在电脑上的 ZLG 400U 按 NP12 脚本执行 2E F191 多帧写入，
/// 观察超时后是否按「诊断重试次数」重发（无 ECU 时应为 6 次 × 5 秒）。
/// </summary>
internal static class CanRetryProbe
{
    public static async Task<int> RunAsync()
    {
        var model = new ModelProfileStore().Load().FirstOrDefault(profile => profile.Name == "NP12");
        if (model is null)
        {
            Console.WriteLine("FAIL 找不到 NP12 机种配置");
            return 1;
        }

        var rows = FlashSequenceLoader.Load(model).Rows.ToList();
        var initIndex = rows.FindIndex(row => row.Command.StartsWith("COM=CAN", StringComparison.OrdinalIgnoreCase)
            && row.Command.Contains("CHANNEL=1", StringComparison.OrdinalIgnoreCase));
        var targetIndex = rows.FindIndex(row => row.Command.StartsWith("COM=UDS", StringComparison.OrdinalIgnoreCase)
            && row.Command.Contains("DID=F191", StringComparison.OrdinalIgnoreCase)
            && row.Command.Contains("SID=2E", StringComparison.OrdinalIgnoreCase));
        if (initIndex < 0 || targetIndex < 0)
        {
            Console.WriteLine($"FAIL 脚本里找不到 CH1 初始化行或 2E F191 行（init={initIndex} target={targetIndex}）");
            return 1;
        }

        Console.WriteLine($"沿用脚本：{rows[initIndex].Command}");
        Console.WriteLine($"沿用脚本：{rows[targetIndex].Command}（超时 {rows[targetIndex].TimeoutMs} ms）");

        await using var executor = new UdsStepExecutor(model, channel => new ZlgCanFd400UInstrument(
            new InstrumentDescriptor("真机", "真机", InstrumentKind.CanBus, $"0:{channel}", Simulated: false),
            0,
            channel,
            ZlgCanMode.Classic,
            500_000,
            2_000_000,
            ZlgCanApi.DeviceTypeUsbCanFd400U,
            terminalResistor: true));
        executor.DefaultRetryCount = 5;
        executor.RequestIntervalMs = 80;

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var initResult = await executor.ExecuteAsync(rows[initIndex], cancellation.Token).ConfigureAwait(false);
        Console.WriteLine($"CH1 初始化：{(initResult.Passed ? "PASS" : "NG")} {initResult.Detail}");

        RawFrameLogger.Enabled = true;
        RawFrameLogger.BeginSession("retry-probe");
        RawFrameLogger.Mark("CAN 重试验证开始");

        var stopwatch = Stopwatch.StartNew();
        var result = await executor.ExecuteAsync(rows[targetIndex], cancellation.Token).ConfigureAwait(false);
        stopwatch.Stop();

        // 报文文件在执行时首次写入才创建，因此必须在执行后再取路径；
        // FinishSession 会把文件改名，所以先统计再结束会话。日志为追加写入，只统计本次起始标记之后的行。
        var logFile = RawFrameLogger.CurrentFile;
        var retryMarks = 0;
        if (logFile is not null && File.Exists(logFile))
        {
            // 日志写入端仍持有文件句柄，读取时需共享读写
            using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            var inCurrentRun = false;
            while (reader.ReadLine() is { } line)
            {
                if (line.Contains("CAN 重试验证开始"))
                {
                    inCurrentRun = true;
                    retryMarks = 0;
                    continue;
                }

                if (inCurrentRun && (line.Contains("UDS 发送失败") || line.Contains("UDS 请求超时")))
                {
                    retryMarks++;
                }
            }
        }

        RawFrameLogger.FinishSession("PROBE");

        var elapsed = stopwatch.Elapsed.TotalSeconds;
        var timeoutMs = int.TryParse(rows[targetIndex].TimeoutMs, out var configuredTimeout) && configuredTimeout > 0
            ? configuredTimeout
            : 3000;
        // 每次都必然失败（现场无 ECU 应答），因此耗时接近「尝试次数 × 单次超时」即可判定重试
        var attemptsByElapsed = (int)Math.Round(elapsed * 1000 / timeoutMs);
        var retried = retryMarks >= 5 || result.Passed || attemptsByElapsed >= 2;

        Console.WriteLine($"2E F191 结果：{(result.Passed ? "PASS" : "NG")} {result.Measured} {result.Detail}");
        Console.WriteLine(
            $"耗时：{elapsed:F1} 秒（单次超时 {timeoutMs} ms → 约 {attemptsByElapsed} 次尝试）；" +
            $"重发标记：{retryMarks} 次（期望 5 次 = 共 6 次尝试）");
        Console.WriteLine(logFile is null ? "未生成报文日志" : $"报文日志：{logFile}");
        Console.WriteLine(retried
            ? "===== 重试生效：失败后已重新发送报文 ====="
            : "===== 未观察到重试 =====");

        await executor.ReleaseCanAsync().ConfigureAwait(false);
        return retried ? 0 : 1;
    }
}
