using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MultiStation.Instruments.Logging;
using MultiStation.Instruments.Protocol.Can.Algorithm;
using MultiStation.Instruments.Protocol.Can.Physical;

namespace MultiStation.Instruments.Drivers.Zlg;

/// <summary>ZLG CAN 通道工作模式：经典 CAN 或 CAN FD。</summary>
public enum ZlgCanMode
{
    Classic,
    CanFd,
}

/// <summary>
/// ZLG USBCANFD-400U / 200U CAN 仪器驱动：
/// 打开设备、设置波特率、初始化并启动通道，按模式收发经典 CAN 或 CAN FD 报文。
/// </summary>
public sealed class ZlgCanFd400UInstrument(
    InstrumentDescriptor descriptor,
    int deviceIndex = 0,
    int channelIndex = 0,
    ZlgCanMode mode = ZlgCanMode.CanFd,
    uint abitBaudRate = ZlgCanFd400UInstrument.DefaultAbitBaudRate,
    uint dbitBaudRate = ZlgCanFd400UInstrument.DefaultDbitBaudRate,
    uint deviceType = ZlgCanApi.DeviceTypeUsbCanFd400U,
    bool terminalResistor = false) : ICanInstrument, ICanBufferFlush, IDisposable
{
    public const uint DefaultAbitBaudRate = 500_000;

    public const uint DefaultDbitBaudRate = 2_000_000;

    private readonly int _deviceIndex = deviceIndex;
    private readonly int _channelIndex = channelIndex;
    private readonly uint _abitBaudRate = abitBaudRate;
    private readonly uint _dbitBaudRate = dbitBaudRate;
    private readonly uint _deviceType = deviceType;
    private readonly ZlgCanMode _mode = mode;
    private readonly bool _terminalResistor = terminalResistor;
    private Channel<CanFrame> _frames = Channel.CreateUnbounded<CanFrame>();
    private ZlgDeviceLease? _lease;
    private ZlgCanApi? _api;
    private uint _deviceHandle;
    private uint _channelHandle;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;

    /// <summary>
    /// 按描述地址创建：格式 "设备序号:通道序号[:模式]"，如 "0:0"、"0:1:classic"。
    /// 省略通道时为 0，省略模式时按 CAN FD。
    /// </summary>
    public ZlgCanFd400UInstrument(InstrumentDescriptor descriptor)
        : this(
            descriptor,
            ParseIndex(descriptor.Address, 0),
            ParseIndex(descriptor.Address, 1),
            ParseMode(descriptor.Address))
    {
    }

    public InstrumentDescriptor Descriptor { get; } = descriptor;

    public InstrumentState State { get; private set; } = InstrumentState.Disconnected;

    public event EventHandler<InstrumentStateChangedEventArgs>? StateChanged;

    /// <summary>已发送报文数量。</summary>
    public int SentCount { get; private set; }

    /// <summary>实际加载的 zlgcan.dll 完整路径；未打开时为 null，便于现场排查驱动版本。</summary>
    public string? LoadedDriverPath => _api?.LoadedPath;

    /// <summary>当前设备句柄；未打开或已释放时为 0。</summary>
    public uint DeviceHandle => _deviceHandle;

    /// <summary>当前通道句柄；未打开或已关闭时为 0。</summary>
    public uint ChannelHandle => _channelHandle;

    public ZlgCanMode Mode => _mode;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (State == InstrumentState.Connected)
        {
            return;
        }

        _lease ??= ZlgDeviceLease.Acquire(_deviceType, _deviceIndex);
        _api = _lease.Api;
        _deviceHandle = _lease.Handle;

        // 内置 120Ω 终端电阻，对应 ZCANPRO 的「终端电阻：使能」
        var terminalEnabled = _terminalResistor;
        if (terminalEnabled)
        {
            // ZLG 属性名本身拼写为 initenal_resistance；旧驱动版本用 terminal_resistor，两个都写
            ApplyDeviceSetting("initenal_resistance", "1");
            ApplyDeviceSetting("terminal_resistor", "1");
        }

        var isoFd = false;
        if (_mode == ZlgCanMode.CanFd)
        {
            ApplyDeviceSetting("protocol", "1");
            // 显式使用 ISO CAN FD（ZLG 属性定义：0=ISO、1=非 ISO），否则部分 ECU 会丢弃报文
            ApplyDeviceSetting("canfd_standard", "0");
            ApplyDeviceSetting("canfd_abit_baud_rate", _abitBaudRate);
            ApplyDeviceSetting("canfd_dbit_baud_rate", _dbitBaudRate);
            isoFd = true;
            InitCanFdChannel();
        }
        else
        {
            // 通道协议必须显式切到经典 CAN，否则沿用上一次的 CAN FD 协议，报文发不出去
            ApplyDeviceSetting("protocol", "0");
            // 不同驱动版本对经典 CAN 波特率属性支持不同：两种属性都写一遍，由驱动取实际支持的那份
            ApplyDeviceSetting("baud_rate", _abitBaudRate);
            ApplyDeviceSetting("canfd_abit_baud_rate", _abitBaudRate);
            InitClassicChannel();
        }

        if (_api.StartCan(_channelHandle) == 0)
        {
            ReleaseDevice();
            throw new IOException($"启动 CAN 通道 {_channelIndex} 失败");
        }

        _frames = Channel.CreateUnbounded<CanFrame>(new UnboundedChannelOptions { SingleReader = true });
        _cts = new CancellationTokenSource();
        _receiveLoop = Task.Run(() => ReceiveLoopAsync(_cts.Token), CancellationToken.None);
        SetState(InstrumentState.Connected);
        RawFrameLogger.Mark(
            $"CAN 打开 DEV{_deviceIndex} CH{_channelIndex} " +
            $"{(_mode == ZlgCanMode.CanFd ? (isoFd ? "FD(ISO)" : "FD(非ISO)") : "CLASSIC")} " +
            $"{_abitBaudRate}/{_dbitBaudRate}" +
            (_mode == ZlgCanMode.CanFd && _dbitBaudRate > _abitBaudRate ? " BRS" : string.Empty) +
            (terminalEnabled ? " TERM" : string.Empty) +
            $" | protocol={(_mode == ZlgCanMode.CanFd ? 1 : 0)}" +
            $" standard={(_mode == ZlgCanMode.CanFd ? "0(ISO)" : "-")}" +
            $" terminal={(_terminalResistor ? 1 : 0)}" +
            $" 设备句柄=0x{_deviceHandle:X} 通道句柄=0x{_channelHandle:X}" +
            $" 驱动={DescribeDriver()}");
        await Task.CompletedTask.ConfigureAwait(false);
    }

    /// <summary>释放资源：断开设备。</summary>
    public void Dispose() => DisconnectAsync().GetAwaiter().GetResult();

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await StopChannelAsync(keepDevice: false).ConfigureAwait(false);
    }

    /// <summary>
    /// 只关闭本通道、保留设备句柄：下次用到时按需重新初始化，
    /// 避免整台设备被反复关闭再打开导致发送失败。
    /// </summary>
    public Task CloseChannelAsync() => StopChannelAsync(keepDevice: true);

    private async Task StopChannelAsync(bool keepDevice)
    {
        var cts = _cts;
        _cts = null;
        cts?.Cancel();
        if (_receiveLoop is not null)
        {
            try
            {
                await _receiveLoop.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 接收循环退出异常不影响设备释放
            }

            _receiveLoop = null;
        }

        cts?.Dispose();

        var driver = DescribeDriver();
        var deviceHandle = _deviceHandle;
        var channelHandle = _channelHandle;
        uint resetResult = 0;
        if (_channelHandle != 0)
        {
            resetResult = _api?.ResetCan(_channelHandle) ?? 0;
            _channelHandle = 0;
        }

        if (!keepDevice)
        {
            _lease?.Dispose();
            _lease = null;
            _api = null;
            _deviceHandle = 0;
            _frames.Writer.TryComplete();
        }

        SetState(InstrumentState.Disconnected);
        RawFrameLogger.Mark(
            $"CAN 关闭 DEV{_deviceIndex} CH{_channelIndex}" +
            (keepDevice ? "（保留设备）" : "（释放设备）") +
            $" | 通道句柄=0x{channelHandle:X} 设备句柄=0x{deviceHandle:X}" +
            $" ResetCAN={resetResult} 驱动={driver}");
    }

    public Task SendAsync(CanFrame frame, CancellationToken cancellationToken = default)
    {
        RequireConnected();
        if (frame.Data.Length == 0 || frame.Data.Length > MaxDataLength)
        {
            throw new ArgumentException($"报文数据长度应为 1~{MaxDataLength} 字节", nameof(frame));
        }

        return _mode == ZlgCanMode.CanFd ? SendCanFdAsync(frame) : SendClassicAsync(frame);
    }

    public async IAsyncEnumerable<CanFrame> ReceiveAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        RequireConnected();
        await foreach (var frame in _frames.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return frame;
        }
    }

    /// <summary>清空驱动侧接收缓冲与本机缓存队列，丢掉上一条请求的残留报文。</summary>
    public void ClearReceiveBuffer()
    {
        try
        {
            _api?.ClearBuffer?.Invoke(_channelHandle);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
        {
            // 通道已关闭或驱动不支持该导出时忽略，仍清空本地队列
        }

        while (_frames.Reader.TryRead(out _))
        {
        }
    }

    private int MaxDataLength => _mode == ZlgCanMode.CanFd ? 64 : 8;

    /// <summary>CAN FD 帧的 BRS 标志：数据段切换到数据波特率。</summary>
    private const byte CanFdBrsFlag = 0x01;

    private Task SendClassicAsync(CanFrame frame)
    {
        var data = new ZlgTransmitData
        {
            Frame = new ZlgCanFrame
            {
                CanId = CanFrameCodec.Encode(frame),
                CanDlc = (byte)frame.Data.Length,
                Data = new byte[8],
            },
            TransmitType = 0,
        };

        Array.Copy(frame.Data, data.Frame.Data, frame.Data.Length);
        var sent = _api!.Transmit(_channelHandle, ref data, 1);
        if (sent == 0)
        {
            throw new IOException($"CAN 报文发送失败（CH{_channelIndex} ID=0x{frame.Id:X}）");
        }

        SentCount++;
        RawFrameLogger.Write(false, _deviceIndex, _channelIndex, frame, canFd: false);
        return Task.CompletedTask;
    }

    private Task SendCanFdAsync(CanFrame frame)
    {
        var data = new ZlgTransmitFdData
        {
            Frame = new ZlgCanFdFrame
            {
                CanId = CanFrameCodec.Encode(frame),
                // zlgcan 的 len 是实际字节数（0~64），不是 CAN FD 的 DLC 编码
                Len = (byte)frame.Data.Length,
                // 数据段波特率高于仲裁段时启用 BRS，FD 帧才会真正切换到数据波特率
                Flags = _dbitBaudRate > _abitBaudRate ? CanFdBrsFlag : (byte)0,
                Data = new byte[64],
            },
            TransmitType = 0,
        };

        Array.Copy(frame.Data, data.Frame.Data, frame.Data.Length);
        var sent = _api!.TransmitFd(_channelHandle, ref data, 1);
        if (sent == 0)
        {
            throw new IOException($"CAN FD 报文发送失败（CH{_channelIndex} ID=0x{frame.Id:X}）");
        }

        SentCount++;
        RawFrameLogger.Write(false, _deviceIndex, _channelIndex, frame, canFd: true);
        return Task.CompletedTask;
    }

    private void InitCanFdChannel()
    {
        var config = new ZlgChannelInitConfig
        {
            CanType = 1,
            CanFd = new ZlgCanFdInitConfig
            {
                AccCode = 0,
                AccMask = 0x1FFF_FFFF,
                Filter = 0,
                Mode = 0,
            },
        };

        _channelHandle = _api!.InitCan(_deviceHandle, (uint)_channelIndex, ref config);
        if (_channelHandle == 0)
        {
            ReleaseDevice();
            throw new IOException($"初始化 CAN FD 通道 {_channelIndex} 失败");
        }
    }

    private void InitClassicChannel()
    {
        var config = new ZlgCanChannelInitConfig
        {
            CanType = 0,
            Can = new ZlgCanInitConfig
            {
                AccCode = 0,
                AccMask = 0xFFFF_FFFF,
                Filter = 0,
                Mode = 0,
            },
        };

        _channelHandle = _api!.InitCanClassic(_deviceHandle, (uint)_channelIndex, ref config);
        if (_channelHandle == 0)
        {
            ReleaseDevice();
            throw new IOException($"初始化经典 CAN 通道 {_channelIndex} 失败");
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var api = _api!;
        if (_mode == ZlgCanMode.CanFd)
        {
            await ReceiveFdLoopAsync(api, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await ReceiveClassicLoopAsync(api, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ReceiveFdLoopAsync(ZlgCanApi api, CancellationToken cancellationToken)
    {
        var buffer = new ZlgReceiveFdData[64];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i].Frame.Data = new byte[64];
        }

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var count = api.ReceiveFd(_channelHandle, buffer, (uint)buffer.Length, 50);
                for (var i = 0u; i < count; i++)
                {
                    var frame = buffer[i].Frame;
                    var length = Math.Min(frame.Len, (byte)64);
                    var decoded = CanFrameCodec.Decode(frame.CanId, frame.Data.AsSpan(0, length));
                    RawFrameLogger.Write(true, _deviceIndex, _channelIndex, decoded, canFd: true);
                    _frames.Writer.TryWrite(decoded);
                }
            }
        }
        catch (Exception)
        {
            SetState(InstrumentState.Fault);
            _frames.Writer.TryComplete();
        }
    }

    private async Task ReceiveClassicLoopAsync(ZlgCanApi api, CancellationToken cancellationToken)
    {
        var buffer = new ZlgReceiveData[64];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i].Frame.Data = new byte[8];
        }

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var count = api.Receive(_channelHandle, buffer, (uint)buffer.Length, 50);
                for (var i = 0u; i < count; i++)
                {
                    var frame = buffer[i].Frame;
                    var length = Math.Min(frame.CanDlc, (byte)8);
                    var decoded = CanFrameCodec.Decode(frame.CanId, frame.Data.AsSpan(0, length));
                    RawFrameLogger.Write(true, _deviceIndex, _channelIndex, decoded, canFd: false);
                    _frames.Writer.TryWrite(decoded);
                }
            }
        }
        catch (Exception)
        {
            SetState(InstrumentState.Fault);
            _frames.Writer.TryComplete();
        }
    }

    /// <summary>
    /// 写入通道属性。ZCAN_SetValue 的返回值不可靠（当前 zlgcan 成功写入也返回 0），
    /// 不能据此判断成败，因此忽略返回值；参数是否生效由随后的 InitCAN/StartCAN 决定。
    /// </summary>
    private void ApplyDeviceSetting(string property, uint value) =>
        ApplyDeviceSetting(property, value.ToString(CultureInfo.InvariantCulture));

    private void ApplyDeviceSetting(string property, string value)
    {
        var path = string.Create(CultureInfo.InvariantCulture, $"{_channelIndex}/{property}");
        _ = _api!.SetValue(_deviceHandle, path, value);
    }

    private string DescribeDriver() => _api?.LoadedPath ?? "未加载";

    private void ReleaseDevice()
    {
        if (_api is null)
        {
            return;
        }

        if (_channelHandle != 0)
        {
            _api.ResetCan(_channelHandle);
            _channelHandle = 0;
        }

        // 同一设备的多个通道共享租约，最后一个通道释放时才真正关闭设备
        _lease?.Dispose();
        _lease = null;
        _deviceHandle = 0;
        _api = null;
    }

    private void RequireConnected()
    {
        if (State != InstrumentState.Connected)
        {
            throw new InvalidOperationException($"仪器「{Descriptor.Name}」未连接，无法收发报文");
        }
    }

    private void SetState(InstrumentState state)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        StateChanged?.Invoke(this, new InstrumentStateChangedEventArgs(state));
    }

    private static int ParseIndex(string address, int position)
    {
        var parts = address.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > position
            && int.TryParse(parts[position], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                ? index
                : 0;
    }

    private static ZlgCanMode ParseMode(string address)
    {
        var parts = address.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 2 && parts[2].Equals("classic", StringComparison.OrdinalIgnoreCase)
            ? ZlgCanMode.Classic
            : ZlgCanMode.CanFd;
    }
}
