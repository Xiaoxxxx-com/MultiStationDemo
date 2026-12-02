using MultiStation.Instruments.Protocol.Can.Physical;

namespace MultiStation.Instruments.Drivers.Zlg;

/// <summary>
/// 整场测试期间持有 ZLG 设备：中途只开关通道，设备句柄始终保持打开，
/// 避免通道重配时把设备关掉又立刻打开而导致打开失败。
/// </summary>
public static class ZlgDeviceSession
{
    /// <summary>占用指定设备；返回的句柄在测试结束时释放。</summary>
    public static IDisposable Hold(string? deviceModel, int deviceIndex) =>
        ZlgDeviceLease.Acquire(ZlgCanApi.ResolveDeviceType(deviceModel), deviceIndex);

    /// <summary>当前设备的通道引用数；0 表示设备已关闭，用于日志与现场排查。</summary>
    public static int ReferenceCount(string? deviceModel, int deviceIndex) =>
        ZlgDeviceLease.ReferenceCount(ZlgCanApi.ResolveDeviceType(deviceModel), deviceIndex);
}
