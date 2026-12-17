using System;
using System.Runtime.InteropServices;

// Core Audio default multimedia endpoint. Preserve vtable order up to GetMute.
static partial class Audio {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void EnumAudioEndpoints(int flow, int mask, out ICollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore(int mode,out IStore store);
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

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore {
        void GetCount(out uint count);
        void GetAt(uint index,out Key key);
        void GetValue(ref Key key,out Variant value);
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)]
    struct Key {public Guid format;public uint index;}
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct Variant {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(8)] public IntPtr data;
        [FieldOffset(8)] public uint number;
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    static object Property(IDevice device,string format,uint index){
        IStore store=null;
        var value=new Variant();
        try {
            device.OpenPropertyStore(0,out store);
            var key=new Key{format=new Guid(format),index=index};
            store.GetValue(ref key,out value);
            switch(value.type){
                case 31:return Marshal.PtrToStringUni(value.data);
                case 19:return value.number;
                case 72:return Marshal.PtrToStructure(value.data,typeof(Guid));
            }
        } catch(COMException){}
        finally {
            PropVariantClear(ref value);
            if(store!=null)Marshal.ReleaseComObject(store);
        }
        return null;
    }
    static T Activate<T>(IDevice device){
        object result;
        var id=typeof(T).GUID;
        device.Activate(ref id,23,IntPtr.Zero,out result);
        return (T)result;
    }
    public static string Name="";
    public static bool Headphones;
    public static int Level = -1;
    public static bool Muted;
    public static void Update(int level = -1, bool toggle = false) {
        IDevices list = null;
        IDevice device = null;
        IVolume endpoint = null;
        try {
            list = (IDevices)new Enumerator();
            list.GetDefaultAudioEndpoint(0, 1, out device);
            if(level<0 && !toggle){
                Name=Property(device,"a45c254e-df1c-4efd-8020-67d146a850e0",14) as string ?? "";
                var form=Property(device,"1da5d803-d492-4edd-8c23-e0c0ffee7f0e",0);
                Headphones=Equals(form,3u)||Equals(form,5u);
            }
            endpoint=Activate<IVolume>(device);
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
            Name="";Headphones=false;
            Level = -1;
            if(toggle || level >= 0) throw;
        } finally {
            if(endpoint != null) Marshal.ReleaseComObject(endpoint);
            if(device != null) Marshal.ReleaseComObject(device);
            if(list != null) Marshal.ReleaseComObject(list);
        }
    }
}
