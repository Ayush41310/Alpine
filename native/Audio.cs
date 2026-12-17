using System;
using System.Runtime.InteropServices;

// Core Audio default multimedia endpoint. Preserve vtable order up to GetMute.
static class Audio {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.Interface)] out IVolume volume);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void RegisterControlChangeNotify(IntPtr notify);
        void UnregisterControlChangeNotify(IntPtr notify);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, IntPtr id);
        void SetMasterVolumeLevelScalar(float level, IntPtr id);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float level, IntPtr id);
        void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr id);
        void GetChannelVolumeLevel(uint channel, out float level);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr id);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    public static int Level = -1;
    public static bool Muted;
    public static void Update(int level = -1, bool toggle = false) {
        IDevices list = null;
        IDevice device = null;
        IVolume endpoint = null;
        try {
            list = (IDevices)new Enumerator();
            list.GetDefaultAudioEndpoint(0, 1, out device);
            var id = typeof(IVolume).GUID;
            device.Activate(ref id, 23, IntPtr.Zero, out endpoint);
            endpoint.GetMute(out Muted);
            if(level >= 0) {
                endpoint.SetMasterVolumeLevelScalar(level / 100f, IntPtr.Zero);
                if(Muted) endpoint.SetMute(false, IntPtr.Zero);
            }
            if(toggle) endpoint.SetMute(!Muted, IntPtr.Zero);
            float value;
            endpoint.GetMasterVolumeLevelScalar(out value);
            endpoint.GetMute(out Muted);
            Level = (int)Math.Round(value * 100);
        } catch (COMException) {
            Level = -1;
            if(toggle || level >= 0) throw;
        } finally {
            if(endpoint != null) Marshal.ReleaseComObject(endpoint);
            if(device != null) Marshal.ReleaseComObject(device);
            if(list != null) Marshal.ReleaseComObject(list);
        }
    }
}
