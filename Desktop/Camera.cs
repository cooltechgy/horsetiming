using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

class Edge
{
    bool high;
    int count;
    public long First;
    public bool Update(bool value,long time)
    {
        if(high==value){count=0;return false;}
        if(count++==0){First=time;return false;}
        count=0;
        return high=value;
    }
}

class Camera : StackPanel
{
    public ComboBox Sources=new(){Foreground=Brushes.Black,Background=Brushes.White,MinWidth=200,Margin=new Thickness(0,6,0,8)};
    public Slider Threshold=new(){Minimum=1,Maximum=100,Value=15,Width=125,VerticalAlignment=VerticalAlignment.Center};
    public WriteableBitmap Picture=new(640,360,96,96,PixelFormats.Bgr32,null);
    public long Last=-10000;
    public Edge Detector=new();
    public nint Receiver;
    public Canvas Screen=new(){Width=640,Height=360,Background=Brushes.Black};
    readonly byte[] pixels=new byte[640*360*4],reference=new byte[640*360*4];
    readonly Rectangle region=new(){Stroke=Brushes.Gold,StrokeThickness=2};
    readonly TextBlock title=new();
    readonly string name;
    Point origin;
    Int32Rect box;
    void SetBox(Int32Rect r){
        box=r;
        Canvas.SetLeft(region,r.X);Canvas.SetTop(region,r.Y);
        region.Width=r.Width;region.Height=r.Height;
    }
    public Camera(bool finish)
    {
        Margin=new Thickness(6);
        name=finish?"FINISH   /   Drag a narrow strip":"GATE   /   Drag over closed doors";
        var bar=new DockPanel();
        DockPanel.SetDock(Threshold,Dock.Right);
        bar.Children.Add(Threshold);bar.Children.Add(title);
        Children.Add(bar);
        var controls=new DockPanel();
        var clear=new Button{Content="Disconnect",Margin=new Thickness(5,6,0,8),Padding=new Thickness(8,4,8,4)};
        clear.Click+=(_,_)=>Sources.SelectedIndex=-1;
        Sources.IsEnabledChanged+=(_,_)=>clear.IsEnabled=Sources.IsEnabled;
        DockPanel.SetDock(clear,Dock.Right);
        controls.Children.Add(clear);
        controls.Children.Add(Sources);
        Children.Add(controls);
        Screen.Children.Add(new Image{Source=Picture});
        Screen.Children.Add(region);
        Children.Add(new Viewbox{Child=Screen});
        SetBox(finish?new(316,70,8,220):new(150,90,340,150));
        Screen.MouseLeftButtonDown+=(_,e)=>{origin=e.GetPosition(Screen);Screen.CaptureMouse();};
        Screen.MouseMove+=(_,e)=>{
            if(!Screen.IsMouseCaptured)return;
            var p=e.GetPosition(Screen);
            int a=(int)Math.Clamp(p.X,0,640),b=(int)Math.Clamp(p.Y,0,360);
            int w=Math.Abs(a-(int)origin.X),h=Math.Abs(b-(int)origin.Y);
            if(w>=2 && h>=2)SetBox(new(Math.Min(a,(int)origin.X),Math.Min(b,(int)origin.Y),w,h));
        };
        Screen.MouseLeftButtonUp+=(_,_)=>Screen.ReleaseMouseCapture();
        Sources.SelectionChanged+=(_,_)=>{
            CloseFeed();
            if(Sources.SelectedItem is string s) Receiver=Ndi.Open(s);
        };
    }
    public void CloseFeed(){
        if(Receiver!=0) Ndi.NDIlib_recv_destroy(Receiver);
        Receiver=0;Last=-10000;
    }
    public bool Poll(long now){
        bool fresh=Ndi.Read(Receiver,pixels);
        if(fresh){
            Last=now;
            Picture.WritePixels(new(0,0,640,360),pixels,2560,0);
        }
        title.Text=$"{name}   {Threshold.Value:0}%   {(now-Last<500?"LIVE":"OFF")}";
        return fresh;
    }
    public void Sample(){
        pixels.CopyTo(reference,0);
        Detector=new();
    }
    public static bool Changed(byte[] frame,byte[] baseline,Int32Rect area,double percent){
        int changed=0;
        for(int y=area.Y;y<area.Y+area.Height;y++)
        for(int x=area.X;x<area.X+area.Width;x++){
            int i=(y*640+x)*4;
            if(Math.Abs(frame[i]-baseline[i])+Math.Abs(frame[i+1]-baseline[i+1])+Math.Abs(frame[i+2]-baseline[i+2])>105)changed++;
        }
        return changed*100>=area.Width*area.Height*percent;
    }
    public bool Trigger()=>Detector.Update(Changed(pixels,reference,box,Threshold.Value),Last);
}
