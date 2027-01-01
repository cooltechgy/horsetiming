using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

class Desk : Window
{
    [STAThread]
    public static int Main(string[] args){
        if(Array.IndexOf(args,"--test")>=0)return GateState.Test() is int rc && rc!=0 ? rc : Race.Test();
        return new Application().Run(new Desk());
    }
    enum Mode { Idle, Armed, Running, Ended }
    Mode mode;
    readonly Camera gate=new(false), finish=new(true);
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(15)};
    readonly TextBlock clock=new(){FontSize=38,FontFamily=new FontFamily("Consolas"),Foreground=Brushes.Aquamarine};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6)};
    readonly TextBox number=new(){Text="1"}, delay=new(){Text="0"}, minimum=new(){Text="30"};
    readonly CheckBox show=new(){Content="Send timer",Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
    readonly StackPanel settings=new(){Orientation=Orientation.Horizontal};
    readonly ListBox log=new(){Background=Brushes.Transparent,Foreground=Brushes.White,BorderThickness=new Thickness(0)};
    readonly byte[] output=new byte[1920*1080*4];
    readonly RenderTargetBitmap card=new(520,120,96,96,PixelFormats.Pbgra32);
    readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"HorseTiming");
    Race race=new();
    string folder="";
    int offset,minMs,raceNo;
    long sent=-100;
    readonly TextBlock discovery=new(){Foreground=Brushes.LightSkyBlue,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6)};
    long nextScan;
    nint finder,tx;
    bool auto,wasVisible;
    GateLink? link;
    GateState signal=new();
    readonly TextBlock radioInfo=new(){VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.Gold};
    readonly ComboBox ports=new(){Width=95,Margin=new Thickness(5),VerticalAlignment=VerticalAlignment.Center};
    readonly TextBox lag=new(){Text="0",Width=52,Padding=new Thickness(4),VerticalAlignment=VerticalAlignment.Center};
    readonly StackPanel radio=new(){Orientation=Orientation.Horizontal};
    int compensation;
    void Wireless(long now){
        if(link==null)return;
        while(link.Read(out var msg)){
            long? start=signal.Accept(msg.line,msg.at,compensation);
            if(start.HasValue && mode==Mode.Armed && now-msg.at<500 && link.Error==null && (!auto||Live(now)))
                Start(start.Value,"Wireless gate");
        }
        radioInfo.Text=link.Error??(signal.Fresh(now)?signal.Display:"Waiting for gate signal");
        if(mode==Mode.Armed && (!signal.Ready(now)||link.Error!=null)){
            mode=Mode.Ended;status.Text="Wireless gate disarmed • Check link and reset";
        }
    }
    public Desk(){
        Title="HorseTiming   •   Guyana Horse Racing";
        Width=1180;Height=825;MinWidth=960;MinHeight=670;
        Background=new SolidColorBrush(Color.FromRgb(13,25,41));Foreground=Brushes.White;FontSize=14;
        var body=new DockPanel{Margin=new Thickness(16)};
        Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        void Row(UIElement item){DockPanel.SetDock(item,Dock.Top);body.Children.Add(item);}
        Row(new TextBlock{Text="GHR    /    RACE TIMING                                      PROVISIONAL",Foreground=Brushes.Gold,FontWeight=FontWeights.Bold});
        Row(clock);
        Row(settings);Row(discovery);
        void Field(string label,TextBox value){
            settings.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});
            value.Width=65;value.Margin=new Thickness(8);value.Padding=new Thickness(5);
            settings.Children.Add(value);
        }
        Field("Race",number);Field("Finish delay (ms)",delay);Field("Minimum (s)",minimum);
        void ButtonFor(Panel panel,string label,Action action){
            var b=new Button{Content=label,Padding=new Thickness(14,9,14,9),Margin=new Thickness(4),
                Background=Brushes.LightCyan,Foreground=Brushes.MidnightBlue,FontWeight=FontWeights.Bold};
            b.Click+=(_,_)=>Guard(action);panel.Children.Add(b);
        }
        ButtonFor(settings,"Refresh NDI",Scan);
        Row(radio);
        radio.Children.Add(new TextBlock{Text="Wireless gate",VerticalAlignment=VerticalAlignment.Center});
        radio.Children.Add(ports);
        void RefreshPorts(){
            ports.ItemsSource=System.IO.Ports.SerialPort.GetPortNames();
            if(ports.Items.Count>0)ports.SelectedIndex=0;
        }
        ports.DropDownOpened+=(_,_)=>{if(link==null)Guard(RefreshPorts);};
        Guard(RefreshPorts);
        var connect=new Button{Content="Connect USB",Padding=new Thickness(12,6,12,6),Margin=new Thickness(4)};
        connect.Click+=(_,_)=>Guard(()=>{
            if(link!=null){
                link.Dispose();link=null;ports.IsEnabled=true;connect.Content="Connect USB";radioInfo.Text="";return;
            }
            if(ports.SelectedItem is not string port)throw new Exception("Select the receiver COM port.");
            signal=new();link=new GateLink(port,watch);ports.IsEnabled=false;connect.Content="Disconnect USB";
            status.Text="Wireless gate replaces gate video. Select only the finish feed or mark manually.";
        });
        radio.Children.Add(connect);
        radio.Children.Add(new TextBlock{Text="  Start lag (ms)  ",VerticalAlignment=VerticalAlignment.Center});
        radio.Children.Add(lag);radioInfo.Margin=new Thickness(10,0,0,0);radio.Children.Add(radioInfo);
        var feeds=new Grid();
        feeds.ColumnDefinitions.Add(new());feeds.ColumnDefinitions.Add(new());
        Grid.SetColumn(finish,1);feeds.Children.Add(gate);feeds.Children.Add(finish);Row(feeds);
        var controls=new WrapPanel();
        ButtonFor(controls,"Arm",Arm);
        ButtonFor(controls,"Manual start",()=>{
            if(mode==Mode.Idle)Arm();
            if(mode==Mode.Armed)Start(watch.ElapsedMilliseconds,"Manual start");
        });
        ButtonFor(controls,"Mark finish",()=>Mark(watch.ElapsedMilliseconds,false));
        ButtonFor(controls,"End",()=>{if(mode==Mode.Running)mode=Mode.Ended;});
        ButtonFor(controls,"Reset",()=>{
            if(mode==Mode.Running && MessageBox.Show("Stop timing and reset?","Race",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            mode=Mode.Idle;race=new();log.Items.Clear();show.IsChecked=false;
            radio.IsEnabled=settings.IsEnabled=gate.Sources.IsEnabled=finish.Sources.IsEnabled=gate.Screen.IsEnabled=finish.Screen.IsEnabled=true;
            status.Text="Ready";
        });
        ButtonFor(controls,"Results",()=>{Directory.CreateDirectory(root);Process.Start(new ProcessStartInfo(root){UseShellExecute=true});});
        controls.Children.Add(show);Row(controls);Row(status);
        log.Height=140;body.Children.Add(log);
        Loaded+=(_,_)=>{
            try{
                finder=Ndi.Init();
                if(finder==0)throw new Exception("Runtime loaded but source discovery could not start.");
                Scan();
            }catch(Exception ex){discovery.Text="NDI input unavailable • "+ex.Message;}
            if(finder!=0){
                try{tx=Ndi.Open("GHR Race Timer",true);}
                catch(Exception ex){status.Text="Timer output unavailable • "+ex.Message;}
            }
            show.IsEnabled=tx!=0;
            timer.Tick+=(_,_)=>Guard(Tick);
            timer.Start();
        };
        Closed+=(_,_)=>{
            timer.Stop();link?.Dispose();gate.CloseFeed();finish.CloseFeed();
            if(tx!=0)Ndi.NDIlib_send_destroy(tx);
            if(finder!=0)Ndi.NDIlib_find_destroy(finder);
            if(tx!=0 || finder!=0)Ndi.NDIlib_destroy();
        };
    }
    void Guard(Action action){
        try{action();}
        catch(Exception ex){status.Text=ex.Message;if(mode!=Mode.Idle)mode=Mode.Ended;show.IsChecked=false;}
    }
    void Scan(){
        nextScan=watch.ElapsedMilliseconds+2000;
        if(finder==0)return;
        var names=Ndi.Sources(finder);
        foreach(var camera in new[]{gate,finish}){
            var list=camera.Sources;
            if(list.IsDropDownOpen)continue;
            for(int i=list.Items.Count-1;i>=0;i--){
                if(i!=list.SelectedIndex && !names.Contains((string)list.Items[i]))list.Items.RemoveAt(i);
            }
            foreach(var name in names)if(!list.Items.Contains(name))list.Items.Add(name);
        }
        discovery.Text=names.Count==0
            ? "NDI loaded • No sources yet. Scanning every 2 seconds. Check the vMix feed in NDI Studio Monitor."
            : $"NDI loaded • {names.Count} sources • Choose gate and finish below. Selected feeds stay connected during scans.";
    }
    void Arm(){
        if(mode!=Mode.Idle)return;
        if(!int.TryParse(number.Text,out raceNo)||raceNo<1||!int.TryParse(delay.Text,out offset)||offset is <-60000 or >60000 ||
           !int.TryParse(minimum.Text,out int sec)||sec is <0 or >86400)
            throw new Exception("Enter a positive race number, delay within ±60000 ms and minimum 0–86400 seconds.");
        minMs=sec*1000;
        if(link!=null){
            if(!int.TryParse(lag.Text,out compensation)||compensation is <0 or >500)
                throw new Exception("Enter measured radio delay from 0 to 500 ms.");
            if(link.Error!=null || !signal.Arm(watch.ElapsedMilliseconds))
                throw new Exception("Wireless start needs a live link and a closed gate.");
        }
        auto=(link==null && gate.Sources.SelectedIndex>=0) || finish.Sources.SelectedIndex>=0;
        if(auto && !Live(watch.ElapsedMilliseconds))throw new Exception(link==null?"Wait for both camera previews to show LIVE.":"Waiting for finish camera.");
        folder=Path.Combine(root,$"{DateTime.Now:yyyyMMdd-HHmmss-fff}-Race-{raceNo}");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"events.csv"),"Event,ElapsedMs,MarkNumber\r\n");
        gate.Sample();finish.Sample();mode=Mode.Armed;
        radio.IsEnabled=settings.IsEnabled=false;
        gate.Sources.IsEnabled=finish.Sources.IsEnabled=gate.Screen.IsEnabled=finish.Screen.IsEnabled=false;
        status.Text=link!=null?"Armed • Waiting for wireless gate":auto?"Armed • Watching gate":"Manual mode • Press Manual start";
    }
    bool Live(long now)=>(link!=null || now-gate.Last<500) && now-finish.Last<500;
    void Save(string kind,long elapsed,Camera camera){
        string entry=$"{kind},{elapsed},{race.Marks.Count}";
        File.AppendAllText(Path.Combine(folder,"events.csv"),entry+"\r\n");
        log.Items.Insert(0,$"{kind}     {Race.Format(elapsed)}");
        if(!auto || watch.ElapsedMilliseconds-camera.Last>=500)return;
        var jpeg=new JpegBitmapEncoder();
        jpeg.Frames.Add(BitmapFrame.Create(camera.Picture));
        using var file=File.Create(Path.Combine(folder,$"{kind}-{elapsed}.jpg"));
        jpeg.Save(file);
    }
    void Start(long time,string kind){
        race.Start=time;mode=Mode.Running;status.Text="Timing • First mark freezes the displayed time";
        Save(kind,0,gate);
    }
    void Mark(long time,bool detected){
        if(mode==Mode.Running && race.Mark(time,detected?offset:0))
            Save(detected?"Crossing":"Manual finish",race.Marks[^1],finish);
    }
    void Tick(){
        long now=watch.ElapsedMilliseconds;
        if(mode==Mode.Idle && finder!=0 && now>=nextScan)Scan();
        bool a=gate.Poll(now),b=finish.Poll(now);
        Wireless(now);
        if(auto && (mode==Mode.Armed || mode==Mode.Running)){
            if(!Live(now)){
                mode=Mode.Ended;show.IsChecked=false;status.Text="Signal lost • Review results and reset";
            }else if(mode==Mode.Armed && link==null && a && gate.Trigger())Start(gate.Detector.First,"Gate");
            else if(mode==Mode.Running && b && now-race.Start-offset>=minMs && finish.Trigger())Mark(finish.Detector.First,true);
        }
        string time=Race.Format(race.Marks.Count>0?race.Marks[0]:mode==Mode.Running?now-race.Start:0);
        clock.Text=$"{time}    {mode}    {race.Marks.Count} marks";
        if(tx==0 || now-sent<33)return;
        sent=now;
        bool visible=show.IsChecked==true && (mode==Mode.Running || race.Marks.Count>0);
        if(visible || wasVisible)Array.Clear(output);
        if(visible){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(Background,null,new Rect(0,0,520,120));
                void Draw(string s,int y,int size,Brush color)=>dc.DrawText(new FormattedText(s,CultureInfo.InvariantCulture,
                    System.Windows.FlowDirection.LeftToRight,new Typeface("Consolas"),size,color,1),new Point(18,y));
                Draw($"RACE {raceNo}   PROVISIONAL",5,26,Brushes.Gold);
                Draw(time,34,64,Brushes.White);
            }
            card.Clear();card.Render(visual);
            card.CopyPixels(new Int32Rect(0,0,520,120),output,7680,(64*1920+1330)*4);
        }
        wasVisible=visible;Ndi.Send(tx,output);
    }
}
