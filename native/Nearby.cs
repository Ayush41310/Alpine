using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Devices.Enumeration;

// Association endpoints include connected peripherals, paired devices, and
// nearby Bluetooth Classic and LE devices advertising themselves to Windows.
sealed class Nearby : IDisposable {
    const string Connected="System.Devices.Aep.IsConnected";
    const string Paired="System.Devices.Aep.IsPaired";
    const string Container="System.Devices.Aep.ContainerId";
    const string Selector="System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR "+
        "System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\"";
    readonly Dictionary<string,DeviceInformation> devices=new Dictionary<string,DeviceInformation>();
    DeviceWatcher watcher;
    bool changed=true,scanning=true;
    string issue="";

    public Nearby(){
        try {
            watcher=DeviceInformation.CreateWatcher(Selector,new[]{Connected,Paired,Container},DeviceInformationKind.AssociationEndpoint);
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
    public object Snapshot(){
        lock(devices){
            if(!changed)return null;
            changed=false;
            try{
                var rows=devices.Values.GroupBy(Group).Select(g=>new {
                    name=g.Select(i=>i.Name).FirstOrDefault(n=>!String.IsNullOrWhiteSpace(n))??"Unnamed device",
                    connected=g.Any(i=>true.Equals(Property(i,Connected))),
                    paired=g.Any(i=>true.Equals(Property(i,Paired))||i.Pairing.IsPaired)
                }).OrderByDescending(i=>i.connected).ThenByDescending(i=>i.paired).ThenBy(i=>i.name).ToArray();
                return new {kind="status",peripherals=rows,btScanning=scanning,btIssue=issue};
            } catch(Exception){return new{kind="status",btScanning=false,btIssue="unavailable"};}
        }
    }
    public void Dispose(){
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
