namespace MultiStation.Instruments;

/// <summary>CAN 总线仪器：报文发送与接收。</summary>
public interface ICanInstrument : IInstrument
{
    Task SendAsync(CanFrame frame, CancellationToken cancellationToken = default);

    IAsyncEnumerable<CanFrame> ReceiveAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// 可主动清空接收缓冲的 CAN 仪器：每次诊断请求前清掉残留报文，
/// 避免上一条请求的响应或总线噪声被误当成本次响应。
/// </summary>
public interface ICanBufferFlush
{
    void ClearReceiveBuffer();
}
