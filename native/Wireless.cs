using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Security;
using System.Threading.Tasks;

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
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Connection {
        public uint mode;
        [MarshalAs(UnmanagedType.LPWStr)] public string profile;
        public IntPtr ssid,bssidList;
        public uint type,flags;
    }
    [DllImport("wlanapi.dll")]
    static extern uint WlanConnect(IntPtr handle,ref Guid adapter,ref Connection parameters,IntPtr reserved);

    // Both WLAN list structures have a count and index before their inline array.
    static IEnumerable<T> Entries<T>(IntPtr list) where T:struct {
        int count=Marshal.ReadInt32(list),size=Marshal.SizeOf(typeof(T));
        for(int i=0;i<count;i++)
            yield return (T)Marshal.PtrToStructure(IntPtr.Add(list,8+i*size),typeof(T));
    }
    public class Entry {
        public string id,name;
        internal Guid adapter;
        internal string profile,hex,auth;
        internal uint type;
        public bool windowsOnly;
        public int signal;
        public bool connected,secure,saved;
    }
    public class Snapshot {
        public Entry[] networks=new Entry[0];
        public string wifiIssue="";
    }
    static Entry Describe(Guid adapter,Network n){
        var hex=BitConverter.ToString(n.ssid,0,(int)n.length).Replace("-","");
        var name=Encoding.UTF8.GetString(n.ssid,0,(int)n.length);
        bool saved=(n.flags&2)!=0 && !String.IsNullOrEmpty(n.profile);
        string auth=n.authentication==1 && n.secure==0?"open":
            n.authentication==7 && n.cipher==4?"WPA2PSK":
            n.authentication==9 && n.cipher==4?"WPA3SAE":null;
        return new Entry{
            id=Selection.Id(adapter+"|"+hex+"|"+n.authentication+"|"+n.cipher+"|"+n.type+"|"+n.profile),
            adapter=adapter,profile=n.profile,hex=hex,type=n.type,auth=auth,
            windowsOnly=!saved && (auth==null || n.type!=1 || n.length==0),
            name=String.IsNullOrWhiteSpace(name)?"Hidden network":name,
            signal=(int)Math.Min(n.quality,100u),secure=n.secure!=0,
            connected=(n.flags&1)!=0,saved=saved
        };
    }

    // Only the SSID bytes from the selected scan entry go into the profile.
    // New connections use a temporary profile. Windows retains saved credentials.
    internal static string TemporaryProfile(Entry entry,string password){
        string shared="";
        if(entry.secure){
            bool raw=entry.auth=="WPA2PSK" && password.Length==64 && password.All(Uri.IsHexDigit);
            if(!raw && (password.Length<8 || password.Length>63 || password.Any(c=>c<32 || c>126)))
                return null;
            shared="<sharedKey><keyType>"+(raw?"networkKey":"passPhrase")+"</keyType>"+
                "<protected>false</protected><keyMaterial>"+SecurityElement.Escape(password)+"</keyMaterial></sharedKey>";
        }
        return "<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">"+
            "<name>Alpine-"+entry.hex+"</name><SSIDConfig><SSID><hex>"+entry.hex+"</hex></SSID></SSIDConfig>"+
            "<connectionType>ESS</connectionType><connectionMode>manual</connectionMode>"+
            "<MSM><security><authEncryption><authentication>"+entry.auth+"</authentication>"+
            "<encryption>"+(entry.secure?"AES":"none")+"</encryption><useOneX>false</useOneX>"+
            "</authEncryption>"+shared+"</security></MSM></WLANProfile>";
    }
    static uint Start(Entry entry,string profile){
        IntPtr handle;
        uint version;
        uint error=WlanOpenHandle(2,IntPtr.Zero,out version,out handle);
        if(error!=0)return error;
        try {
            var options=new Connection{mode=entry.saved?0u:1u,profile=profile,type=entry.type};
            var adapter=entry.adapter;
            return WlanConnect(handle,ref adapter,ref options,IntPtr.Zero);
        } finally {WlanCloseHandle(handle,IntPtr.Zero);}
    }
    public static async Task<string> Join(Entry entry,string password){
        if(entry.windowsOnly)return "Use the Windows network picker to finish signing in.";
        var profile=entry.saved?entry.profile:TemporaryProfile(entry,password);
        if(profile==null)return "Enter 8–63 printable characters or use the Windows network picker.";
        uint error=Start(entry,profile);
        profile=password=null;
        if(error!=0)return "Windows couldn’t start the connection. Try the network picker.";
        // A successful WlanConnect only queues the request.
        for(int i=0;i<24;i++){
            await Task.Delay(650);
            if(Read(false).networks.Any(n=>n.connected && n.adapter==entry.adapter && n.hex==entry.hex &&
                n.secure==entry.secure && (!entry.saved || entry.profile==n.profile)))return "";
        }
        return entry.secure && !entry.saved?"Couldn’t connect. Check the password and try again.":
            "Windows couldn’t confirm the connection. Check signal strength and try again.";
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
                        items.Add(Describe(id,n));
                    }
                } finally { WlanFreeMemory(list); }
            }
            result.wifiIssue=denied?"permission":!found?"adapter":!read?"unavailable":"";
            result.networks=items.GroupBy(n=>new{n.hex,n.secure})
                .Select(g=>g.OrderByDescending(n=>n.connected).ThenByDescending(n=>n.saved).ThenByDescending(n=>n.signal).First())
                .OrderByDescending(n=>n.connected).ThenByDescending(n=>n.signal).ThenBy(n=>n.name).ToArray();
        } catch(Exception){ result.wifiIssue="unavailable"; }
        finally{
            if(adapters!=IntPtr.Zero)WlanFreeMemory(adapters);
            if(handle!=IntPtr.Zero)WlanCloseHandle(handle,IntPtr.Zero);
        }
        return result;
    }
}
