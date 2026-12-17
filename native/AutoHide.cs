using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Alpine {
    const int SlideDuration=135;
    int revealDelay=80, hideDelay=260;
    bool edgeActive;
    readonly Timer edgeTimer=new Timer{Interval=32};
    readonly Stopwatch clock=Stopwatch.StartNew();
    long pendingSince=-1, previousFrame;
    int screenTop, slideOffset;
    double reveal;
    bool showing;

    // No transparent window or reserved strip is needed to detect the screen edge.
    void PollEdge(object sender,EventArgs args){
        if(!edgeActive || !ready)return;
        CheckPointer(Cursor.Position,Control.MouseButtons!=MouseButtons.None,clock.ElapsedMilliseconds);
    }

    void CheckPointer(Point cursor,bool dragging,long now){
        if(opened){
            if(!showing || reveal<1)HoldBar();
            pendingSince=-1;
            return;
        }
        int y=cursor.Y-screenTop;
        bool onScreen=cursor.X>=Left && cursor.X<Left+Width && y>=0;
        bool atEdge=onScreen && y<Px(2) && !dragging;
        bool inside=onScreen && y<Px(barHeight);
        bool wanted=showing || reveal>0 ? inside : atEdge;
        if(wanted==showing)pendingSince=-1;
        else{
            if(pendingSince<0)pendingSince=now;
            if(now-pendingSince>=(wanted?revealDelay:hideDelay)){
                showing=wanted;
                pendingSince=-1;
                previousFrame=now;
            }
        }

        double target=showing?1:0;
        if(reveal==target)return;
        double step=SystemInformation.IsMenuAnimationEnabled?
            Math.Max(1,now-previousFrame)/(double)SlideDuration:1;
        previousFrame=now;
        reveal=showing?Math.Min(1,reveal+step):Math.Max(0,reveal-step);
        edgeTimer.Interval=reveal==target?32:15;
        if(reveal==0){
            Hide();
            SlideTo(0);
            return;
        }
        // Ease out and clip the portion that would extend onto a monitor above this one.
        SlideTo((int)Math.Round(Px(barHeight)*(1-reveal)*(1-reveal)));
        if(!Visible){TopMost=true;Show();}
    }

    void SlideTo(int offset){
        if(slideOffset==offset)return;
        slideOffset=offset;
        Top=screenTop-offset;
        Clip(flyout);
    }

    // Opening a menu from the tray or shortcut skips both the dwell and animation.
    void HoldBar(){
        showing=true;reveal=1;pendingSince=-1;
        SlideTo(0);
        if(!Visible){TopMost=true;Show();}
    }

    void ConfigureEdge(bool auto){
        // Repeated window checks must not restart an in-progress dwell or close an open menu.
        if(auto==edgeActive)return;
        edgeActive=auto;
        edgeTimer.Enabled=auto && !smoke && ready;
        pendingSince=-1;
        SlideTo(0);
        if(!auto){showing=true;reveal=1;return;}
        if(opened)HoldBar();
        else{
            showing=false;reveal=0;
            if(Visible)Hide();
        }
    }
}
