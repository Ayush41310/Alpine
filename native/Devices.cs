using System;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Networking.Connectivity;
using Windows.Storage.Streams;

class Devices {
    // Adapt the inbox Windows Runtime metadata to .NET Framework tasks.
    internal static Task<T> Await<T>(IAsyncOperation<T> operation) {
        var task = new TaskCompletionSource<T>();
        operation.Completed = (op,status) => {
            try { task.SetResult(op.GetResults()); }
            catch(Exception ex) { task.SetException(ex); }
        };
        return task.Task;
    }
    public Radio Wifi, Bluetooth;
    public string Network = "";
    public string Title = "", Artist = "", Art = "";
    public bool Playing;
    public int Brightness = -1;
    GlobalSystemMediaTransportControlsSessionManager manager;
    string lastTrack = "";
    public async Task Refresh() {
        try {
            var profile = NetworkInformation.GetConnectionProfiles().FirstOrDefault(p=>p.IsWlanConnectionProfile &&
                p.GetNetworkConnectivityLevel()!=NetworkConnectivityLevel.None);
            Network = profile==null ? "" : profile.WlanConnectionProfileDetails.GetConnectedSsid()??profile.ProfileName;
        } catch { Network = ""; }
        try {
            var radios = await Await(Radio.GetRadiosAsync());
            Wifi = radios.FirstOrDefault(r=>r.Kind==RadioKind.WiFi);
            Bluetooth = radios.FirstOrDefault(r=>r.Kind==RadioKind.Bluetooth);
        } catch { Wifi = Bluetooth = null; }
        try {
            if(manager==null) manager=await Await(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var session=manager.GetCurrentSession();
            if(session==null) { Title=Artist=Art=lastTrack=""; Playing=false; return; }
            Playing=session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var track=await Await(session.TryGetMediaPropertiesAsync());
            Title=track.Title; Artist=track.Artist;
            if(lastTrack!=Title+"|"+Artist){
                lastTrack=Title+"|"+Artist;
                Art="";
                if(track.Thumbnail!=null) {
                    using(var stream=await Await(track.Thumbnail.OpenReadAsync())){
                        if(stream.Size<600000 && stream.Size>0) {
                            using(var reader=new DataReader(stream)){
                                uint size=await Await(reader.LoadAsync((uint)stream.Size));
                                byte[] bytes=new byte[size];
                                reader.ReadBytes(bytes);
                                Art="data:image/jpeg;base64,"+Convert.ToBase64String(bytes);
                            }
                        }
                    }
                }
            }
        } catch { manager=null; }
    }
    public static bool? IsOn(Radio radio) {
        try { if(radio!=null) return radio.State==RadioState.On; } catch {}
        return null;
    }
    public async Task<bool> ToggleRadio(string key) {
        try {
            var radio=key=="wifi"?Wifi:Bluetooth;
            if(radio==null || await Await(Radio.RequestAccessAsync())!=RadioAccessStatus.Allowed) return false;
            return await Await(radio.SetStateAsync(radio.State==RadioState.On?RadioState.Off:RadioState.On))==RadioAccessStatus.Allowed;
        } catch { return false; }
    }
    public static int GetBrightness() {
        try {
            using(var searcher=new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
            using(var result=searcher.Get()) {
                foreach(ManagementObject monitor in result)
                    using(monitor) return Convert.ToInt32(monitor["CurrentBrightness"]);
            }
        } catch(ManagementException) {}
        catch(UnauthorizedAccessException) {}
        return -1;
    }
    string brightnessPath;
    public bool SetBrightness(int value) {
        try {
            if(brightnessPath==null){
                using(var searcher=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessMethods"))
                using(var result=searcher.Get()) {
                    foreach(ManagementObject monitor in result) using(monitor) {
                        brightnessPath=monitor.Path.Path;
                        break;
                    }
                }
            }
            if(brightnessPath==null)return false;
            using(var monitor=new ManagementObject(brightnessPath))
                return Convert.ToUInt32(monitor.InvokeMethod("WmiSetBrightness",new object[]{(uint)0,(byte)value}))==0;
        } catch {brightnessPath=null;throw;}
    }
}
