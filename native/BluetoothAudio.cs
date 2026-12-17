using System;
using System.Runtime.InteropServices;

// Follow the render endpoint to its adapter and ask the driver for a single
// Bluetooth reconnect. A matching container ID is required, never a name.
static partial class Audio {
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICollection {
        void GetCount(out uint count);
        void Item(uint index,out IDevice device);
    }
    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITopology {
        void GetConnectorCount(out uint count);
        void GetConnector(uint index,out IConnector connector);
    }
    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector {
        void GetConnectorType(out int type);
        void GetDataFlow(out int flow);
        void ConnectTo(IConnector other);
        void Disconnect();
        void IsConnected(out int connected);
        void GetConnectedTo(out IConnector other);
        void GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KsProperty {public Guid set; public uint id,flags;}
    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl {
        void KsProperty(ref KsProperty property,uint size,IntPtr data,uint length,out uint returned);
    }

    public static bool RequestReconnect(Guid container){
        if(container==Guid.Empty)return false;
        IDevices list=null;
        ICollection outputs=null;
        try {
            list=(IDevices)new Enumerator();
            list.EnumAudioEndpoints(0,8,out outputs); // DEVICE_STATE_UNPLUGGED
            uint count;
            outputs.GetCount(out count);
            for(uint i=0;i<count;i++){
                IDevice device=null,adapter=null;
                ITopology topology=null;
                IConnector connector=null;
                IKsControl control=null;
                try {
                    outputs.Item(i,out device);
                    if(!container.Equals(Property(device,"8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C",2)))continue;
                    topology=Activate<ITopology>(device);
                    topology.GetConnector(0,out connector);
                    string id;
                    connector.GetDeviceIdConnectedTo(out id);
                    list.GetDevice(id,out adapter);
                    control=Activate<IKsControl>(adapter);
                    var request=new KsProperty{
                        set=new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"),
                        id=0,flags=1 // KSPROPERTY_ONESHOT_RECONNECT, KSPROPERTY_TYPE_GET
                    };
                    uint returned;
                    control.KsProperty(ref request,(uint)Marshal.SizeOf(request),IntPtr.Zero,0,out returned);
                    return true;
                } catch(COMException){}
                finally {
                    foreach(object item in new object[]{control,adapter,connector,topology,device})
                        if(item!=null)Marshal.ReleaseComObject(item);
                }
            }
        } finally {
            if(outputs!=null)Marshal.ReleaseComObject(outputs);
            if(list!=null)Marshal.ReleaseComObject(list);
        }
        return false;
    }
}
