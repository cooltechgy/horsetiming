using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

class TrackerWindow:Window
{
    static string Model=>System.IO.Path.Combine(AppContext.BaseDirectory,"yolox_tiny.onnx");
    [STAThread] static int Main(string[] args){
        if(args.Contains("--test")){
            using var d=new Detector(Model);
            var f=new Follow();
            f.Select(new(400,100,55,50,1));
            return d.Predict(new byte[640*360*4],2,.7f).Count==0 && f.Match(new(){new(410,100,55,50,1)}) &&
                f.Drive(.25f,0).pan>0 && !f.Match(new())?0:1;
        }
        return new Application().Run(new TrackerWindow());
    }
    readonly ComboBox inputs=new(){Width=300},kind=new(){Width=125,ItemsSource=new[]{"Car","Horse","Motorcycle","Bicycle","Person","All vehicles"},SelectedIndex=0};
    readonly TextBlock info=new(){Text="Loading detector…",Foreground=Brushes.Aquamarine,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5)};
    readonly TextBlock stats=new(){Margin=new Thickness(5)};
    readonly Canvas overlay=new(){Width=640,Height=360,Background=Brushes.Transparent};
    readonly WriteableBitmap view=new(640,360,96,96,PixelFormats.Bgr32,null);
    readonly Slider speed=new(){Width=115,Minimum=.03,Maximum=.65,Value=.18},confidence=new(){Width=115,Minimum=.15,Maximum=.9,Value=.35};
    readonly CheckBox zoom=new(){Content="Auto zoom"},invertX=new(){Content="Reverse pan"},invertY=new(){Content="Reverse tilt"};
    readonly Button move=new(){Content="Enable PTZ"};
    readonly MediaPlayer player=new();
    readonly RenderTargetBitmap video=new(640,360,96,96,PixelFormats.Pbgra32);
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    readonly Ptz ptz=new();
    readonly Follow follow=new();
    readonly byte[] pixels=new byte[640*360*4];
    Detector? detector;
    List<Box> boxes=new();
    nint finder,rx;
    bool busy,closed,file,tracking,paused;
    float pan,tilt;
    long generation,nextScan,lastFrame,lastDetection;
    int misses;
    static long Now=>Environment.TickCount64;

    public TrackerWindow(){
        Title="HorseTracker   /   Pixel Perfect Productions";Width=1180;Height=820;MinWidth=900;MinHeight=640;
        Background=new SolidColorBrush(Color.FromRgb(12,22,36));Foreground=Brushes.White;FontSize=14;
        var root=new DockPanel{Margin=new Thickness(18)};
        Content=root;
        var top=new WrapPanel();var bottom=new StackPanel();var options=new WrapPanel();var actions=new WrapPanel();
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        bottom.Children.Add(stats);bottom.Children.Add(options);bottom.Children.Add(actions);bottom.Children.Add(info);
        var grid=new Grid{Width=640,Height=360,Background=Brushes.Black};
        grid.Children.Add(new Image{Source=view});grid.Children.Add(overlay);
        root.Children.Add(new Viewbox{Child=grid,Margin=new Thickness(4,10,4,8)});
        void Add(Panel panel,FrameworkElement item){
            item.VerticalAlignment=VerticalAlignment.Center;item.Margin=new Thickness(5);
            if(item is Button b){b.Padding=new Thickness(13,8,13,8);b.FontWeight=FontWeights.SemiBold;}
            if(item is CheckBox c)c.Foreground=Brushes.White;
            panel.Children.Add(item);
        }
        void ButtonAt(Panel panel,string text,Action action){
            var b=new Button{Content=text};b.Click+=(_,_)=>Try(action);Add(panel,b);
        }
        Add(top,new TextBlock{Text="GHR  /  TRACKER",FontSize=19,FontWeight=FontWeights.Bold,Foreground=Brushes.Aquamarine});
        Add(top,inputs);ButtonAt(top,"Connect NDI",Connect);ButtonAt(top,"Open video",Open);
        ButtonAt(top,"Play / Pause",()=>{if(file){if(paused)player.Play();else player.Pause();paused=!paused;}});
        Add(top,kind);
        Add(options,new TextBlock{Text="Speed"});Add(options,speed);
        Add(options,new TextBlock{Text="Confidence"});Add(options,confidence);
        Add(options,zoom);Add(options,invertX);Add(options,invertY);
        ButtonAt(actions,"Start tracking",()=>{
            if(follow.Target==null || Now-lastDetection>400){info.Text="Click a current detection first.";return;}
            tracking=true;info.Text="Preview tracking • camera stationary";
        });
        Add(actions,move);
        move.Click+=(_,_)=>Try(()=>{
            if(ptz.Active){ptz.Stop();info.Text="Preview only";return;}
            if(!tracking || rx==0 || misses!=0 || Now-lastDetection>300){info.Text="Start tracking a live NDI target first.";return;}
            info.Text=ptz.Enable(rx)?"Camera enabled • Esc to stop":"Source has no NDI PTZ control. Connect to the camera directly.";
        });
        var stop=new Button{Content="STOP   /   Esc",Background=Brushes.Salmon};
        Add(actions,stop);stop.Click+=(_,_)=>Stop("Stopped • click another target");
        ButtonAt(actions,"Disconnect",Disconnect);
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)Stop("Stopped");};
        Deactivated+=(_,_)=>{if(ptz.Active)Stop("Window inactive • PTZ stopped");};
        kind.SelectionChanged+=(_,_)=>{generation++;boxes.Clear();Stop("Object changed");Draw();};
        overlay.MouseLeftButtonDown+=(_,e)=>{
            var p=e.GetPosition(overlay);
            var selected=boxes.Where(b=>b.Contains(p.X,p.Y)).OrderBy(b=>b.W*b.H).FirstOrDefault();
            Stop(selected==null?"Click inside a detection":"Selected • press Start tracking");
            follow.Select(selected);Draw();
        };
        player.MediaEnded+=(_,_)=>{Stop("Replay • select again");player.Position=TimeSpan.Zero;player.Play();};
        player.MediaFailed+=(_,e)=>{if(file){Disconnect();info.Text=e.ErrorException.Message;}};
        Loaded+=async (_,_)=>{
            try{
                detector=await Task.Run(()=>new Detector(Model));
                if(closed){detector.Dispose();return;}
                try{finder=Ndi.Init();}catch(Exception err){info.Text="Video mode • "+err.Message;}
                if(finder!=0)info.Text="Select an NDI source or open a video";
                timer.Tick+=(_,_)=>Try(Tick);timer.Start();
            }catch(Exception ex){info.Text="Startup error • "+ex.Message;}
        };
        Closed+=(_,_)=>{
            closed=true;timer.Stop();Disconnect();ptz.Dispose();
            if(finder!=0){Ndi.NDIlib_find_destroy(finder);Ndi.NDIlib_destroy();}
            if(!busy)detector?.Dispose();
        };
    }
    void Try(Action a){try{a();}catch(Exception e){Stop(e.Message);}}
    void Stop(string message){
        ptz.Stop();pan=tilt=0;tracking=false;follow.Select(null);misses=0;info.Text=message;move.Content="Enable PTZ";
    }
    void Disconnect(){
        Stop("Disconnected");generation++;file=false;paused=false;player.Close();
        if(rx!=0)Ndi.NDIlib_recv_destroy(rx);
        rx=0;boxes.Clear();overlay.Children.Clear();Array.Clear(pixels);
        view.WritePixels(new(0,0,640,360),pixels,2560,0);
    }
    void Connect(){
        if(inputs.SelectedItem is not string source)return;
        Disconnect();rx=Ndi.Open(source);lastFrame=Now;
        info.Text=rx==0?"Cannot open NDI receiver":"Waiting for "+source;
    }
    void Open(){
        Stop("Preview only");
        var picker=new OpenFileDialog{Filter="Video|*.mp4;*.wmv;*.avi;*.mov|All files|*.*"};
        if(picker.ShowDialog()!=true)return;
        Disconnect();file=true;player.IsMuted=true;player.Open(new Uri(picker.FileName));player.Play();
        info.Text="Video simulation • click a detection";
    }
    void Tick(){
        long now=Now;
        if(finder!=0 && now>nextScan && !inputs.IsDropDownOpen && !ptz.Active){
            nextScan=now+2500;
            var sources=Ndi.Sources(finder);
            if(!sources.SequenceEqual(inputs.Items.Cast<string>())){
                var selected=inputs.SelectedItem;inputs.ItemsSource=sources;
                inputs.SelectedItem=selected;
                if(inputs.SelectedIndex<0 && sources.Count>0)inputs.SelectedIndex=0;
            }
        }
        move.Content=ptz.Active?"Disable PTZ":"Enable PTZ";
        if(file){
            if(busy || paused || !player.HasVideo)return;
            var dv=new DrawingVisual();
            using(var c=dv.RenderOpen())c.DrawVideo(player,new Rect(0,0,640,360));
            video.Render(dv);video.CopyPixels(pixels,2560,0);
        }else{
            if(rx==0)return;
            if(!Ndi.Read(rx,pixels)){
                if(now-lastFrame>450){Stop("No NDI frames • check the source");boxes.Clear();overlay.Children.Clear();}
                return;
            }
            if(now-lastFrame>450 && tracking)Stop("Feed interrupted • select again");
            lastFrame=now;
        }
        view.WritePixels(new(0,0,640,360),pixels,2560,0);
        if(!busy)Analyze(now);
    }
    async void Analyze(long time){
        busy=true;
        var id=generation;
        var frame=(byte[])pixels.Clone();
        int category=new[]{2,17,3,1,0,80}[kind.SelectedIndex];
        float threshold=(float)confidence.Value;
        try{
            var result=await Task.Run(()=>detector!.Predict(frame,category,threshold));
            if(id!=generation || closed)return;
            if(!file && (Now-time>400 || Now-lastFrame>400)){Stop("Slow inference • movement stopped");return;}
            boxes=result;lastDetection=time;
            if(follow.Target!=null){
                if(!follow.Match(boxes)){
                    ptz.Stop();
                    info.Text="Target uncertain • PTZ disabled";
                    if(++misses>=3)Stop("Target lost • select again");
                }else{
                    misses=0;
                    if(tracking && ptz.Active){
                        var (x,y,z)=follow.Drive((float)speed.Value,zoom.IsChecked==true?.32f:0);
                        pan=x==0?0:pan+Math.Clamp(x-pan,-.06f,.06f);
                        tilt=y==0?0:tilt+Math.Clamp(y-tilt,-.06f,.06f);
                        ptz.Move(invertX.IsChecked==true?-pan:pan,invertY.IsChecked==true?-tilt:tilt,z,zoom.IsChecked==true);
                    }
                }
            }
            stats.Text=$"{(file?"VIDEO":"NDI")}    •    {boxes.Count} detected    •    {Now-time} ms inference    •    {(ptz.Active?"PTZ ACTIVE":tracking?"TRACKING PREVIEW":"PREVIEW")}    •    Click a box to select";
            Draw();
        }catch(Exception ex){Stop(ex.Message);}
        finally{busy=false;if(closed)detector?.Dispose();}
    }
    void Draw(){
        overlay.Children.Clear();
        foreach(var b in boxes){
            var color=b==follow.Target?Brushes.Gold:Brushes.Aquamarine;
            var rect=new Rectangle{Width=b.W,Height=b.H,Stroke=color,StrokeThickness=1.5};
            Canvas.SetLeft(rect,b.X-b.W/2);Canvas.SetTop(rect,b.Y-b.H/2);overlay.Children.Add(rect);
            var label=new TextBlock{Text=$" {kind.SelectedItem} {b.Score:P0} ",FontSize=10,Background=color,Foreground=Brushes.Black};
            Canvas.SetLeft(label,b.X-b.W/2);Canvas.SetTop(label,Math.Max(0,b.Y-b.H/2-14));overlay.Children.Add(label);
        }
    }
}
