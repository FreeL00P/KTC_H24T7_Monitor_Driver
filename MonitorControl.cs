using System.ComponentModel;
using System.Runtime.InteropServices;

namespace KtcMonitorControl;

internal static class MonitorControl
{
    private const byte Brightness = 0x10;
    private const int InvalidDdcciCommand = unchecked((int)0xC0262589);

    internal static int Read() => WithMonitor(handle =>
    {
        var (current, maximum) = ReadRange(handle);
        return (int)Math.Round(100.0 * current / maximum);
    });

    internal static int Write(int percent) => WithMonitor(handle =>
    {
        var (_, maximum) = ReadRange(handle);
        var value = (uint)Math.Round((double)percent * maximum / 100);
        CheckDdcci(() => SetVCPFeature(handle, Brightness, value));

        Thread.Sleep(150);
        var (current, readMaximum) = ReadRange(handle);
        return (int)Math.Round(100.0 * current / readMaximum);
    });

    private static (uint Current, uint Maximum) ReadRange(nint handle)
    {
        uint current = 0;
        uint maximum = 0;
        CheckDdcci(() => GetVCPFeatureAndVCPFeatureReply(handle, Brightness, nint.Zero, out current, out maximum));
        if (maximum == 0 || current > maximum)
            throw new InvalidOperationException("显示器返回了无效的调节范围。");
        return (current, maximum);
    }

    private static void CheckDdcci(Func<bool> call)
    {
        for (int attempt = 1; !call(); attempt++)
        {
            int error = Marshal.GetLastWin32Error();
            if (error != InvalidDdcciCommand || attempt == 3)
                throw new Win32Exception(error);
            Thread.Sleep(100 * attempt);
        }
    }

    private static T WithMonitor<T>(Func<nint, T> operation)
    {
        var handles = new List<PhysicalMonitor>();
        var matches = new List<nint>();
        try
        {
            if (!EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
                {
                    var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                    if (!GetMonitorInfo(monitor, ref info) ||
                        !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0)
                        return true;

                    var physical = new PhysicalMonitor[count];
                    if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical))
                        return true;

                    handles.AddRange(physical);
                    foreach (var device in physical)
                    {
                        if (device.Description.Contains("H24T7", StringComparison.OrdinalIgnoreCase))
                            matches.Add(device.Handle);
                    }

                    if (physical.Length == 1 && !matches.Contains(physical[0].Handle) && IsH24T7(info.DeviceName))
                        matches.Add(physical[0].Handle);
                    return true;
                }, 0))
                throw new Win32Exception();

            return matches.Count switch
            {
                1 => operation(matches[0]),
                0 => throw new InvalidOperationException("找不到可控制的 H24T7 显示器。"),
                _ => throw new InvalidOperationException("检测到多台 H24T7，无法确定要调整哪一台。")
            };
        }
        finally
        {
            foreach (var device in handles)
                DestroyPhysicalMonitor(device.Handle);
        }
    }

    private static bool IsH24T7(string displayName)
    {
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        if (!EnumDisplayDevices(displayName, 0, ref device, 1))
            return false;

        bool matches = device.DeviceId.Contains("#SKG2428#", StringComparison.OrdinalIgnoreCase);
        device.Size = Marshal.SizeOf<DisplayDevice>();
        return matches && !EnumDisplayDevices(displayName, 1, ref device, 1);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        internal nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        internal int Size;
        internal NativeRect Monitor;
        internal NativeRect Work;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string DeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        internal int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] internal string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string RegistryKey;
    }

    private delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string display, uint index, ref DisplayDevice device, uint flags);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] devices);

    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitor(nint handle);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(nint handle, byte feature, nint type, out uint current, out uint maximum);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetVCPFeature(nint handle, byte feature, uint value);
}
