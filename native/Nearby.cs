using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;

// The UI selects an entry by an opaque key. Only the native host resolves it.
static class Selection {
    static readonly string salt=Guid.NewGuid().ToString();
    public static string Id(string target){
        using(var hash=SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(salt+target)));
    }
}

// Association endpoints include connected peripherals, paired devices, and
// nearby Bluetooth Classic and LE devices advertising themselves to Windows.
sealed class Nearby : IDisposable {
    const string Connected="System.Devices.Aep.IsConnected";
    const string Paired="System.Devices.Aep.IsPaired";
    const string Container="System.Devices.Aep.ContainerId";
    const string Selector="System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR "+
        "System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\"";
    readonly Dictionary<string,DeviceInformation> devices=new Dictionary<string,DeviceInformation>();
    // Keep a requested LE link alive beyond the lifetime of the flyout.
    readonly Dictionary<string,BluetoothLEDevice> links=new Dictionary<string,BluetoothLEDevice>();
    DeviceWatcher watcher;
    bool changed=true,scanning=true;
    string issue="";

    readonly bool connectedOnly;
    public Nearby(bool connectedOnly=false){
        this.connectedOnly=connectedOnly;
        try {
            string query=connectedOnly?"("+Selector+") AND "+Connected+":=System.StructuredQueryType.Boolean#True":Selector;
            watcher=DeviceInformation.CreateWatcher(query,new[]{Connected,Paired,Container,"System.Devices.Aep.ProtocolId"},DeviceInformationKind.AssociationEndpoint);
            watcher.Added+=Added;
            watcher.Updated+=Updated;
            watcher.Removed+=Removed;
            watcher.EnumerationCompleted+=Complete;
            watcher.Stopped+=Stopped;
            watcher.Start();
        } catch(Exception){
            lock(devices){issue="unavailable";scanning=false;changed=true;}
        }
    }
    void Added(DeviceWatcher source,DeviceInformation item){
        lock(devices){devices[item.Id]=item;changed=true;}
    }
    void Updated(DeviceWatcher source,DeviceInformationUpdate update){
        lock(devices){
            DeviceInformation item;
            if(!devices.TryGetValue(update.Id,out item))return;
            try{item.Update(update);changed=true;}catch(Exception){}
        }
    }
    void Removed(DeviceWatcher source,DeviceInformationUpdate update){
        lock(devices){devices.Remove(update.Id);changed=true;}
    }
    void Complete(DeviceWatcher source,object arg){
        lock(devices){scanning=false;changed=true;}
    }
    void Stopped(DeviceWatcher source,object arg){
        lock(devices){scanning=false;changed=true;if(source.Status==DeviceWatcherStatus.Aborted)issue="unavailable";}
    }
    static object Property(DeviceInformation item,string key){
        object value;
        return item.Properties.TryGetValue(key,out value)?value:null;
    }
    static string Group(DeviceInformation item){
        var id=Property(item,Container);
        return id==null || id.Equals(Guid.Empty)?item.Id:id.ToString();
    }
    static bool Online(DeviceInformation item){return true.Equals(Property(item,Connected));}
    static bool IsPaired(DeviceInformation item){return true.Equals(Property(item,Paired))||item.Pairing.IsPaired;}
    static bool LowEnergy(DeviceInformation item){
        return String.Equals(Convert.ToString(Property(item,"System.Devices.Aep.ProtocolId")).Trim('{','}'),
            "bb7bb05e-5972-42b5-94fc-76eaa7084d49",StringComparison.OrdinalIgnoreCase) ||
            item.Id.StartsWith("BluetoothLE",StringComparison.OrdinalIgnoreCase);
    }
    public bool IsOnline(string key,string endpoint){
        lock(devices)return devices.Values.Any(d=>(d.Id==endpoint || Group(d)==key) && Online(d));
    }
    internal bool HasConnections {get{lock(devices)return devices.Values.Any(Online);}}
    public async Task<string> Join(string id,Nearby connected){
        DeviceInformation item;
        string group;
        lock(devices){
            item=devices.Values.Where(d=>Selection.Id(Group(d))==id)
                .OrderByDescending(Online).ThenByDescending(IsPaired).ThenBy(LowEnergy).FirstOrDefault();
            if(item==null)return "Device no longer available. Refresh and try again.";
            if(Online(item))return "";
            group=Group(item);
        }
        bool pairing=!IsPaired(item);
        if(pairing){
            var result=await Devices.Await(item.Pairing.PairAsync());
            if(result.Status!=DevicePairingResultStatus.Paired && result.Status!=DevicePairingResultStatus.AlreadyPaired)
                return "Pairing didn’t finish. Put the device in pairing mode and try again.";
            await Task.Delay(1500);
        }
        if(connected.IsOnline(group,item.Id))return "";
        Guid container;
        bool audio=Guid.TryParse(group,out container) && await Task.Run(()=>Audio.RequestReconnect(container));
        if(!audio && !LowEnergy(item)){
            // Request fresh services from the selected Classic device. The
            // system owns its profiles, including accessory-initiated HID.
            using(var classic=await Devices.Await(BluetoothDevice.FromIdAsync(item.Id))){
                if(classic!=null)await Devices.Await(classic.GetRfcommServicesAsync(BluetoothCacheMode.Uncached));
            }
        }
        BluetoothLEDevice ble=null;
        try {
            if(!audio && LowEnergy(item)){
                ble=await Devices.Await(BluetoothLEDevice.FromIdAsync(item.Id));
                if(ble!=null){
                    var result=await Devices.Await(ble.GetGattServicesAsync(BluetoothCacheMode.Uncached));
                    foreach(var service in result.Services)service.Dispose();
                }
            }
            for(int i=0;i<(audio?24:10);i++){
                await Task.Delay(500);
                if(!connected.IsOnline(group,item.Id))continue;
                if(ble!=null){
                    BluetoothLEDevice previous;
                    if(connected.links.TryGetValue(item.Id,out previous))previous.Dispose();
                    connected.links[item.Id]=ble;
                    ble=null;
                }
                return "";
            }
        } finally {if(ble!=null)ble.Dispose();}
        return pairing?"Paired. Wake the device or finish connecting in Bluetooth settings.":
            "No active connection. Wake the device or try Bluetooth settings.";
    }
    public object Snapshot(){
        lock(devices){
            if(!changed)return null;
            changed=false;
            try{
                var groups=devices.Values.GroupBy(Group);
                if(connectedOnly){
                    foreach(var id in links.Keys.ToArray()){
                        if(links[id].ConnectionStatus==BluetoothConnectionStatus.Connected)continue;
                        links[id].Dispose();
                        links.Remove(id);
                    }
                    var names=groups.Where(g=>g.Any(Online)).Select(g=>g.Select(d=>d.Name)
                        .FirstOrDefault(n=>!String.IsNullOrWhiteSpace(n))??"Unnamed device").OrderBy(n=>n);
                    return new{kind="status",bluetoothNames=String.Join(", ",names)};
                }
                var rows=groups.Select(g=>new {
                    id=Selection.Id(g.Key),
                    name=g.Select(i=>i.Name).FirstOrDefault(n=>!String.IsNullOrWhiteSpace(n))??"Unnamed device",
                    connected=g.Any(Online),
                    paired=g.Any(IsPaired)
                }).OrderByDescending(i=>i.connected).ThenByDescending(i=>i.paired).ThenBy(i=>i.name).ToArray();
                return new {kind="status",peripherals=rows,btScanning=scanning,btIssue=issue};
            } catch(Exception){return new{kind="status",btScanning=false,btIssue="unavailable"};}
        }
    }
    public void Dispose(){
        foreach(var link in links.Values)link.Dispose();
        links.Clear();
        if(watcher==null)return;
        watcher.Added-=Added;
        watcher.Updated-=Updated;
        watcher.Removed-=Removed;
        watcher.EnumerationCompleted-=Complete;
        watcher.Stopped-=Stopped;
        try{
            if(watcher.Status==DeviceWatcherStatus.Started || watcher.Status==DeviceWatcherStatus.EnumerationCompleted)
                watcher.Stop();
        }catch(Exception){}
    }
}
