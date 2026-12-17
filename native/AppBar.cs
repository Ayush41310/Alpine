using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A dedicated reservation keeps the work area fixed while the visible flyout changes size.
sealed class Reservation : Form {
    [StructLayout(LayoutKind.Sequential)] struct Box { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Data {
        public int size;
        public IntPtr window;
        public int callback,edge;
        public Box rect;
        public IntPtr param;
    }
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(int message,ref Data data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    const int Callback = 0x8042;
    readonly int recreated=RegisterWindowMessage("TaskbarCreated");
    bool registered, positioning;
    public Action<bool> Fullscreen;
    public Action<Rectangle> Placed;
    public int BarHeight;
    public Reservation(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        Opacity=0;StartPosition=FormStartPosition.Manual;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
    }
    Data Info(){
        return new Data{size=Marshal.SizeOf(typeof(Data)),window=Handle,callback=Callback,edge=1};
    }
    public void Place(){
        if(positioning||IsDisposed)return;
        positioning=true;
        try{
            var data=Info();
            if(!registered) registered=SHAppBarMessage(0,ref data)!=UIntPtr.Zero;
            var screen=Screen.PrimaryScreen.Bounds;
            data.rect=new Box{left=screen.Left,top=screen.Top,right=screen.Right,bottom=screen.Top+BarHeight};
            SHAppBarMessage(2,ref data);
            data.rect.bottom=data.rect.top+BarHeight;
            SHAppBarMessage(3,ref data);
            Bounds=Rectangle.FromLTRB(data.rect.left,data.rect.top,data.rect.right,data.rect.bottom);
            Placed(Bounds);
        } finally { positioning=false; }
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==Callback && registered){
            if(m.WParam.ToInt32()==1)Place();
            if(m.WParam.ToInt32()==2)Fullscreen(m.LParam!=IntPtr.Zero);
        }
        if(m.Msg==recreated && registered){registered=false;Place();}
        base.WndProc(ref m);
    }
    public void Release(){
        if(registered){var data=Info();registered=false;SHAppBarMessage(1,ref data);}
        Hide();
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        Release();
        base.OnFormClosing(e);
    }
}
