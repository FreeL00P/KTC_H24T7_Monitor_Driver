using System.Runtime.InteropServices;

namespace KtcMonitorControl;

internal static class EndpointVolume
{
    private static readonly PropertyKey FriendlyName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);

    internal static int Read() => WithEndpoint(volume =>
    {
        volume.GetMasterVolumeLevelScalar(out float value);
        return (int)Math.Round(100 * value);
    });

    internal static int Write(int percent) => WithEndpoint(volume =>
    {
        volume.SetMasterVolumeLevelScalar(percent / 100f, nint.Zero);
        volume.GetMasterVolumeLevelScalar(out float value);
        return (int)Math.Round(100 * value);
    });

    private static T WithEndpoint<T>(Func<IAudioEndpointVolume, T> operation)
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            // Render endpoints only, in the active state.
            enumerator.EnumAudioEndpoints(0, 1, out var devices);
            try
            {
                devices.GetCount(out uint count);
                IMMDevice? match = null;
                try
                {
                    for (uint index = 0; index < count; index++)
                    {
                        devices.Item(index, out var device);
                        try
                        {
                            if (!IsH24T7(device))
                                continue;
                            if (match is not null)
                                throw new InvalidOperationException("检测到多个 H24T7 音频输出。");

                            match = device;
                        }
                        finally
                        {
                            if (!ReferenceEquals(match, device))
                                Marshal.ReleaseComObject(device);
                        }
                    }

                    if (match is null)
                        throw new InvalidOperationException("找不到 H24T7 音频输出。请确认 HDMI 或 DisplayPort 音频设备已启用。");

                    var endpointId = typeof(IAudioEndpointVolume).GUID;
                    match.Activate(in endpointId, 23, nint.Zero, out var instance);
                    try
                    {
                        return operation((IAudioEndpointVolume)instance);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(instance);
                    }
                }
                finally
                {
                    if (match is not null)
                        Marshal.ReleaseComObject(match);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(devices);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private static bool IsH24T7(IMMDevice device)
    {
        device.OpenPropertyStore(0, out var properties);
        try
        {
            properties.GetValue(in FriendlyName, out var value);
            try
            {
                // VT_LPWSTR
                return value.Type == 31 && Marshal.PtrToStringUni(value.Data)?.Contains(
                    "H24T7", StringComparison.OrdinalIgnoreCase) == true;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(properties);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private readonly record struct PropertyKey(Guid FormatId, uint PropertyId);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        internal ushort Type;
        private ushort Reserved1;
        private ushort Reserved2;
        private ushort Reserved3;
        internal nint Data;
        private nint ExtraData;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, uint stateMask, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(in Guid interfaceId, uint context, nint activationParameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        void OpenPropertyStore(uint access, out IPropertyStore properties);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(nint callback);
        void UnregisterControlChangeNotify(nint callback);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, nint eventContext);
        void SetMasterVolumeLevelScalar(float level, nint eventContext);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
    }
}
