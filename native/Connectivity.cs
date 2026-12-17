using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;

sealed partial class Alpine {
    string discovery="";
    Nearby nearby,connectedDevices;
    Wireless.Entry[] visibleNetworks=new Wireless.Entry[0];
    bool joining;
    async Task Join(string value){
        if(joining || discovery=="")return;
        string id="",radio=discovery,error="";
        joining=true;
        try {
            var selection=json.Deserialize<Dictionary<string,string>>(value);
            id=selection["id"];
            if(radio!=selection["radio"])return;
            Post(new{kind="status",joining=id,joinIssue="",joinRadio=radio});
            if(radio=="wifi"){
                var entry=visibleNetworks.FirstOrDefault(n=>n.id==id);
                if(entry==null)error="Network no longer available. Refresh and try again.";
                else if(!entry.connected)error=await Task.Run(()=>Wireless.Join(entry,selection["password"]));
            } else if(Devices.IsOn(devices.Bluetooth)==false){
                error="Turn on Bluetooth to connect.";
            } else {
                error=await nearby.Join(id,connectedDevices);
            }
        } catch(Exception){
            error=radio=="wifi"?"Couldn’t connect. Try the Windows network picker.":
                "Couldn’t connect. Check the device in Bluetooth settings.";
        } finally {
            joining=false;
            if(ready){
                Post(new{kind="status",joining="",joinIssue=error,joinRadio=radio});
                if(discovery==radio && radio=="wifi")SetDiscovery(radio);
                RefreshStatus();
            }
        }
    }
    int generation,refreshTicks;
    bool readingWifi,changingHotspot;
    bool? lastRadio;
    string previousWifi="";

    static NetworkOperatorTetheringManager HotspotManager(){
        var profile=NetworkInformation.GetInternetConnectionProfile();
        return profile==null?null:NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
    }
    void HotspotStatus(){
        bool? enabled=null;
        uint clients=0;
        try{
            var manager=HotspotManager();
            if(manager!=null){
                var state=manager.TetheringOperationalState;
                if(state==TetheringOperationalState.On || state==TetheringOperationalState.Off)
                    enabled=state==TetheringOperationalState.On;
                if(enabled==true)clients=manager.ClientCount;
            }
        }catch(Exception){}
        Post(new{kind="status",hotspot=enabled,clients,hotspotBusy=changingHotspot});
    }
    async Task ChangeHotspot(bool enable){
        if(changingHotspot)return;
        changingHotspot=true;
        Post(new{kind="status",hotspotBusy=true});
        bool fallback=false;
        try{
            var manager=HotspotManager();
            if(manager==null)fallback=true;
            else if(manager.TetheringOperationalState!=(enable?TetheringOperationalState.On:TetheringOperationalState.Off)){
                var action=enable?manager.StartTetheringAsync():manager.StopTetheringAsync();
                var result=await Devices.Await(action);
                fallback=result.Status!=TetheringOperationStatus.Success;
            }
        }catch(Exception){fallback=true;}
        finally{
            changingHotspot=false;
            if(ready)HotspotStatus();
        }
        if(fallback && ready)Desktop.Run("hotspotSettings","");
    }

    void SetDiscovery(string key){
        generation++;
        visibleNetworks=new Wireless.Entry[0];
        if(nearby!=null){nearby.Dispose();nearby=null;}
        discovery=key=="wifi"||key=="bluetooth"?key:"";
        refreshTicks=0;readingWifi=false;previousWifi="";
        if(discovery=="wifi"){
            lastRadio=Devices.IsOn(devices.Wifi);
            HotspotStatus();
            if(lastRadio!=false)ReadNetworks(true);
            else Post(new{kind="status",networks=new object[0],wifiIssue="",wifiScanning=false});
        }else if(discovery=="bluetooth"){
            lastRadio=Devices.IsOn(devices.Bluetooth);
            Post(new{kind="status",peripherals=new object[0],btIssue="",btScanning=true});
            nearby=new Nearby();
        }
    }
    async void ReadNetworks(bool scan){
        if(readingWifi)return;
        readingWifi=true;
        int token=generation;
        try {
            // WlanScan returns before Windows has populated its cache. Display
            // cached entries immediately, then read the completed scan.
            if(scan){
                previousWifi="";
                Post(new{kind="status",wifiScanning=true});
            }
            for(int pass=0;pass<(scan?2:1);pass++){
                if(pass>0)await Task.Delay(3500);
                if(token!=generation||!ready)return;
                var snapshot=await Task.Run(()=>Wireless.Read(scan && pass==0));
                if(token!=generation||!ready)return;
                visibleNetworks=snapshot.networks;
                bool waiting=scan && pass==0 && snapshot.wifiIssue=="";
                var data=json.Serialize(new{kind="status",snapshot.networks,snapshot.wifiIssue,wifiScanning=waiting});
                if(data!=previousWifi){
                    view.CoreWebView2.PostWebMessageAsJson(data);
                    previousWifi=data;
                }
                if(!waiting)break;
            }
        }catch(Exception){
            if(token==generation && ready)Post(new{kind="status",wifiIssue="unavailable",wifiScanning=false});
        }finally{if(token==generation)readingWifi=false;}
    }
    void PollDiscovery(){
        if(connectedDevices!=null){
            var update=connectedDevices.Snapshot();
            if(update!=null)Post(update);
        }
        if(discovery=="")return;
        var radio=Devices.IsOn(discovery=="wifi"?devices.Wifi:devices.Bluetooth);
        if(radio!=lastRadio){SetDiscovery(discovery);return;}
        if(nearby!=null){
            var status=nearby.Snapshot();
            if(status!=null)Post(status);
        }
        if(discovery=="wifi" && ++refreshTicks%10==0){
            HotspotStatus();
            if(radio!=false)ReadNetworks(refreshTicks%50==0);
        }
    }

    // Explicit, read-only integration check. Report counts and permission
    // states only. Device and network names must never go into diagnostics.
    async Task TestConnectivity(){
        var core=view.CoreWebView2;
        Console.WriteLine("Audio endpoint available={0} named={1}",Audio.Level>=0,Audio.Name.Length>0);
        if(Audio.Level>=0 && Audio.Name.Length==0)throw new Exception("Default output name missing.");
        var example=new Wireless.Entry{hex="412642",auth="WPA2PSK",secure=true};
        var xml=new System.Xml.XmlDocument();
        xml.LoadXml(Wireless.TemporaryProfile(example,"abc&<xyz"));
        if(xml.GetElementsByTagName("keyMaterial")[0].InnerText!="abc&<xyz")throw new Exception("Profile escaping failed.");
        await core.ExecuteScriptAsync("document.querySelector('[data-id=wifi]').click()");
        await Task.Delay(4250);
        if(discovery!="wifi" || !opened)throw new Exception("Wi-Fi panel did not start discovery.");
        var snapshot=await Task.Run(()=>Wireless.Read(false));
        int connected=0;
        foreach(var network in snapshot.networks)if(network.connected)connected++;
        Console.WriteLine("WLAN count={0} connected={1} issue={2}",snapshot.networks.Length,connected,snapshot.wifiIssue);
        var rows=await core.ExecuteScriptAsync("document.querySelectorAll('.wifi .discovery-items .device-line').length");
        if(snapshot.networks.Length>0 && rows=="0")throw new Exception("Networks did not reach Wi-Fi panel");
        Console.WriteLine("Wi-Fi panel rows="+rows);
        if(connected>0 && devices.Network.Length>0 &&
            await core.ExecuteScriptAsync("document.querySelector('[data-id=wifi]').title.includes(document.querySelector('.wifi .device-name').textContent)")!="true")
            throw new Exception("Missing connected network tooltip.");
        await core.ExecuteScriptAsync("document.querySelector('.wifi .choice button')?.click()");
        await Task.Delay(180);
        if(snapshot.networks.Length>connected && await core.ExecuteScriptAsync("!!document.querySelector('.wifi .join button')")!="true")
            throw new Exception("Wi-Fi selection failed.");
        Console.WriteLine("Hotspot toggle supported: "+await core.ExecuteScriptAsync("!!document.querySelector('[aria-label=\"Mobile hotspot\"]')"));
        Post(new{kind="close"});
        await Task.Delay(250);
        await core.ExecuteScriptAsync("document.querySelector('[data-id=controls]').click()");
        await Task.Delay(250);
        await core.ExecuteScriptAsync("document.querySelector('[aria-label=\"Bluetooth devices\"]').click()");
        await Task.Delay(4500);
        PollDiscovery();
        await Task.Delay(350);
        if(!opened || discovery!="bluetooth")
            throw new Exception("Bluetooth panel did not start discovery.");
        if(await core.ExecuteScriptAsync(@"(()=>{const rows=document.querySelectorAll('.discovery-items [aria-label=Connected] .device-name');
            const sub=document.querySelector('.discovery-heading');
            return !!sub && rows.length>0})()")=="true" && !connectedDevices.HasConnections)
            throw new Exception("Connected Bluetooth watcher missed the active device.");
        Console.WriteLine("Bluetooth radio="+Devices.IsOn(devices.Bluetooth)+" counts [total,connected,paired,nearby,error]="+
            await core.ExecuteScriptAsync(@"(()=>{const n=s=>document.querySelectorAll('.discovery-items '+s+' .device-line').length;return [n(''),n('[aria-label=Connected]'),n('[aria-label=Paired]'),n('[aria-label=Nearby]'),document.body.innerText.includes('finish discovery')]})()"));
        Post(new{kind="close"});
        await Task.Delay(300);
        if(nearby!=null || discovery!="")throw new Exception("Discovery was not stopped.");
    }
}
