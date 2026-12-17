using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

// Native WLAN gives one list per adapter, including the current association
// even when a VPN or Ethernet is the preferred route for internet traffic.
static class Wireless {
    [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint version,IntPtr reserved,out uint negotiated,out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr handle,IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern uint WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr list);
    [DllImport("wlanapi.dll")] static extern uint WlanScan(IntPtr handle,ref Guid id,IntPtr ssid,IntPtr ies,IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern uint WlanGetAvailableNetworkList(IntPtr handle,ref Guid id,uint flags,IntPtr reserved,out IntPtr list);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Adapter {
        public Guid id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string description;
        public uint state;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Network {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string profile;
        public uint length;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)] public byte[] ssid;
        public uint type,bssids,connectable,reason,phyCount;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=8)] public uint[] phys;
        public uint more,quality,secure,authentication,cipher,flags,reserved;
    }
    // Both WLAN list structures have a count and index before their inline array.
    static IEnumerable<T> Entries<T>(IntPtr list) where T:struct {
        int count=Marshal.ReadInt32(list),size=Marshal.SizeOf(typeof(T));
        for(int i=0;i<count;i++)
            yield return (T)Marshal.PtrToStructure(IntPtr.Add(list,8+i*size),typeof(T));
    }
    public class Entry {
        public string name;
        public int signal;
        public bool connected,secure,saved;
    }
    public class Snapshot {
        public Entry[] networks=new Entry[0];
        public string wifiIssue="";
    }
    public static Snapshot Read(bool scan){
        var result=new Snapshot();
        IntPtr handle=IntPtr.Zero,adapters=IntPtr.Zero;
        var items=new List<Entry>();
        try {
            uint version;
            if(WlanOpenHandle(2,IntPtr.Zero,out version,out handle)!=0 ||
                WlanEnumInterfaces(handle,IntPtr.Zero,out adapters)!=0){
                result.wifiIssue="unavailable";return result;
            }
            bool found=false,denied=false,read=false;
            foreach(var adapter in Entries<Adapter>(adapters)){
                found=true;
                var id=adapter.id;
                if(scan && WlanScan(handle,ref id,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==5)denied=true;
                IntPtr list;
                uint error=WlanGetAvailableNetworkList(handle,ref id,0,IntPtr.Zero,out list);
                if(error==5)denied=true;
                if(error!=0)continue;
                try {
                    read=true;
                    foreach(var n in Entries<Network>(list)){
                        if(n.length>32)continue;
                        var name=Encoding.UTF8.GetString(n.ssid,0,(int)n.length);
                        items.Add(new Entry{
                            name=String.IsNullOrWhiteSpace(name)?"Hidden network":name,
                            signal=(int)Math.Min(n.quality,100u),secure=n.secure!=0,
                            connected=(n.flags&1)!=0,saved=(n.flags&2)!=0
                        });
                    }
                } finally { WlanFreeMemory(list); }
            }
            result.wifiIssue=denied?"permission":!found?"adapter":!read?"unavailable":"";
            result.networks=items.GroupBy(n=>new{n.name,n.secure})
                .Select(g=>g.OrderByDescending(n=>n.connected).ThenByDescending(n=>n.signal).First())
                .OrderByDescending(n=>n.connected).ThenByDescending(n=>n.signal).ThenBy(n=>n.name).ToArray();
        } catch(Exception){ result.wifiIssue="unavailable"; }
        finally{
            if(adapters!=IntPtr.Zero)WlanFreeMemory(adapters);
            if(handle!=IntPtr.Zero)WlanCloseHandle(handle,IntPtr.Zero);
        }
        return result;
    }
}
