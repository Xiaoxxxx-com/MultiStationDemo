using System.Globalization;
using System.IO;
using MultiStation.Instruments;
using MultiStation.Instruments.Drivers.Zlg;
using MultiStation.Instruments.Protocol.Can.Physical;
using MultiStation.Instruments.Protocol.Uds.Physical;
using MultiStation.Instruments.Simulation;
using MultiStation.Platform.Core.Production;

namespace MultiStation.Ui.Desktop;

/// <summary>
/// 从机模拟：用同一台 ZLG CAN 卡的 CH2 / CH3 分别扮演主 ECU 与 CCU，
/// 让 CH0 / CH1 上的测试上位机在没有真实 ECU 时也能按原有规则跑通完整 UDS 流程。
/// 通道的协议（经典 CAN / CAN FD）与波特率跟随序列中的 COM=CAN 指令，
/// 22 服务的应答数据取自序列中配置的期望值，脚本判定逻辑不做任何放宽。
/// </summary>
public sealed class UdsSlaveSimulation : IAsyncDisposable
{
    /// <summary>主 ECU 从机固定占用 CH2。</summary>
    private const int MainSlaveChannel = 2;

    /// <summary>CCU 从机固定占用 CH3。</summary>
    private const int CcuSlaveChannel = 3;

    private readonly List<ICanInstrument> _buses = [];
    private readonly List<SimulatedUdsEcu> _ecus = [];

    /// <summary>按机种与烧录序列启动两个从机；任一通道失败时自动回滚。</summary>
    public static async Task<UdsSlaveSimulation> StartAsync(
        ModelProfile model,
        IReadOnlyList<TestSequenceRow> rows,
        CancellationToken cancellationToken = default)
    {
        var simulation = new UdsSlaveSimulation();
        try
        {
            var mainConfig = ResolveChannelConfig(rows, model, 0);
            var ccuConfig = ResolveChannelConfig(rows, model, 1);
            await simulation
                .AddEcuAsync(mainConfig, MainSlaveChannel, CollectReadData(rows, 0), cancellationToken)
                .ConfigureAwait(false);
            await simulation
                .AddEcuAsync(ccuConfig, CcuSlaveChannel, CollectReadData(rows, 1), cancellationToken)
                .ConfigureAwait(false);
            return simulation;
        }
        catch
        {
            await simulation.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var ecu in _ecus)
        {
            await ecu.DisposeAsync().ConfigureAwait(false);
        }

        _ecus.Clear();

        foreach (var bus in _buses)
        {
            try
            {
                await bus.DisconnectAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException)
            {
                // 关闭失败不影响其余通道释放
            }
        }

        _buses.Clear();
    }

    private async Task AddEcuAsync(
        CanChannelConfig config,
        int slaveChannel,
        Dictionary<ushort, byte[]> readData,
        CancellationToken cancellationToken)
    {
        var descriptor = new InstrumentDescriptor(
            $"slave{slaveChannel}",
            $"模拟从机 CH{slaveChannel}",
            InstrumentKind.CanBus,
            string.Create(CultureInfo.InvariantCulture, $"{config.DeviceIndex}:{slaveChannel}:{config.Mode}"),
            Simulated: false);

        var bus = new ZlgCanFd400UInstrument(
            descriptor,
            deviceIndex: config.DeviceIndex,
            channelIndex: slaveChannel,
            mode: string.Equals(config.Mode, "fd", StringComparison.OrdinalIgnoreCase)
                ? ZlgCanMode.CanFd
                : ZlgCanMode.Classic,
            abitBaudRate: config.BaudRate,
            dbitBaudRate: config.DataBaudRate,
            deviceType: ZlgCanApi.ResolveDeviceType(config.DeviceModel),
            // 测试通道已开启终端电阻时从机不再重复并联，避免把总线负载拉到 30Ω
            terminalResistor: !config.TerminalResistor);

        _buses.Add(bus);
        await bus.ConnectAsync(cancellationToken).ConfigureAwait(false);

        var options = new IsoTpOptions
        {
            TxId = config.RequestId,
            RxId = config.ResponseId,
            ExtendedId = config.RequestId > 0x7FF,
            P2Milliseconds = 5000,
            P2ExtendedMilliseconds = 30000,
            FlowControlTimeoutMilliseconds = 5000,
        };

        var ecu = new SimulatedUdsEcu(bus, options, readData, acceptAnyKey: true);
        ecu.Start();
        _ecus.Add(ecu);
    }

    /// <summary>
    /// 按序列中的 COM=CAN 指令解析指定通道的协议与波特率；
    /// 同一通道有多条时以最后一条为准（与执行器顺序应用一致）。
    /// </summary>
    private static CanChannelConfig ResolveChannelConfig(
        IReadOnlyList<TestSequenceRow> rows,
        ModelProfile model,
        int channel)
    {
        var requestId = channel == 0 ? model.RequestId : model.CcuRequestId;
        var responseId = channel == 0 ? model.ResponseId : model.CcuResponseId;
        var config = new CanChannelConfig(
            model.CanDeviceModel,
            model.CanDeviceIndex,
            channel,
            model.CanMode,
            model.BaudRate,
            model.DataBaudRate,
            requestId,
            responseId);

        foreach (var row in rows)
        {
            if (!row.Command.StartsWith("COM=CAN", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var command = ParseCommand(row.Command);
            if (command.TryGetValue("ACTION", out var action)
                && action.Equals("CLOSE", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rowChannel = ParseInt(command, "CHANNEL", 0);
            if (rowChannel != channel)
            {
                continue;
            }

            config = new CanChannelConfig(
                ValueOrDefault(command, "DEVICE", config.DeviceModel),
                ParseInt(command, "INDEX", config.DeviceIndex),
                channel,
                ValueOrDefault(command, "MODE", config.Mode),
                ParseUInt(command, "BAUD", config.BaudRate),
                ParseUInt(command, "DBIT", config.DataBaudRate),
                ParseHexId(command, "REQID", config.RequestId),
                ParseHexId(command, "RESPID", config.ResponseId),
                ParseInt(command, "TERM", 0) != 0);
        }

        return config;
    }

    /// <summary>收集指定通道上 22 服务的数据表（DID → 期望值），作为从机的应答数据；未配置期望值时返回空数据。</summary>
    private static Dictionary<ushort, byte[]> CollectReadData(IReadOnlyList<TestSequenceRow> rows, int channel)
    {
        var result = new Dictionary<ushort, byte[]>();
        foreach (var row in rows)
        {
            if (!row.Command.StartsWith("COM=UDS", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var command = ParseCommand(row.Command);
            if (!command.TryGetValue("SID", out var sid)
                || !int.TryParse(sid, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sidValue)
                || sidValue != 0x22
                || !command.TryGetValue("DID", out var didText))
            {
                continue;
            }

            var rowChannel = ParseInt(command, "CHANNEL", 0);
            if (rowChannel != channel)
            {
                continue;
            }

            if (!ushort.TryParse(didText, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var did))
            {
                continue;
            }

            result[did] = string.IsNullOrWhiteSpace(row.Equal)
                ? []
                : FlashSequenceLoader.ParseHex(row.Equal, $"{row.Project} 的期望值");
        }

        return result;
    }

    private static string ValueOrDefault(Dictionary<string, string> command, string key, string fallback) =>
        command.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    private static int ParseInt(Dictionary<string, string> command, string key, int fallback) =>
        int.TryParse(
            ValueOrDefault(command, key, string.Empty),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var value)
            ? value
            : fallback;

    private static uint ParseUInt(Dictionary<string, string> command, string key, uint fallback) =>
        uint.TryParse(
            ValueOrDefault(command, key, string.Empty),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var value)
            ? value
            : fallback;

    private static int ParseHexId(Dictionary<string, string> command, string key, int fallback) =>
        int.TryParse(
            ValueOrDefault(command, key, string.Empty).Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase),
            NumberStyles.HexNumber,
            CultureInfo.InvariantCulture,
            out var value)
            ? value
            : fallback;

    private static Dictionary<string, string> ParseCommand(string command)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var segment in command.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = segment.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            result[segment[..separator].Trim()] = segment[(separator + 1)..].Trim();
        }

        return result;
    }
}
