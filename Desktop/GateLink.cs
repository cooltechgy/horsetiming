using System;
using System.IO.Ports;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

sealed class GateLink : IDisposable
{
    readonly SerialPort port;
    readonly ConcurrentQueue<(string line,long at)> inbox=new();
    volatile bool closed;
    public volatile string? Error;
    public GateLink(string name,Stopwatch clock){
        port=new SerialPort(name,115200){ReadTimeout=300};
        try{port.Open();port.DiscardInBuffer();}
        catch{port.Dispose();throw;}
        _=Task.Run(()=>{
            while(!closed){
                try{
                    string line=port.ReadLine().Trim();
                    if(inbox.Count>=32){Error="Serial backlog";break;}
                    inbox.Enqueue((line,clock.ElapsedMilliseconds));
                }catch(TimeoutException){}
                catch(Exception ex){Error=ex.Message;break;}
            }
        });
    }
    public bool Read(out (string line,long at) entry)=>inbox.TryDequeue(out entry);
    public void Dispose(){closed=true;port.Dispose();}
}

sealed class GateState
{
    uint boot,seq,edge;
    long seen=-10000,armedAt;
    bool open,armed;
    public string Display="Waiting for radio";
    public bool Fresh(long now)=>boot!=0 && now-seen<5000;
    public bool Arm(long now){
        armedAt=now;
        return armed=Fresh(now)&&!open;
    }
    public long? Accept(string line,long at,int latency){
        var fields=line.Split(',');
        if(fields.Length!=8 || fields[0]!="G1" ||
           !uint.TryParse(fields[1],out var id)||id==0||
           !uint.TryParse(fields[2],out var n)||
           !uint.TryParse(fields[3],out var count)||
           fields[4] is not ("0" or "1")||
           !uint.TryParse(fields[5],out var age)||
           !ushort.TryParse(fields[6],out var mv)||
           !int.TryParse(fields[7],out var rssi))return null;
        if(id==boot && n<=seq)return null;
        if(id!=boot || !Fresh(at))armed=false;
        bool rising=!open && fields[4]=="1" && count==edge+1;
        boot=id;seq=n;edge=count;seen=at;open=fields[4]=="1";
        Display=$"{(open?"OPEN":"CLOSED")}  •  {rssi} dBm  •  ~{mv/1000.0:0.00} V";
        if(!armed || !open)return null;
        armed=false;
        long start=at-age-latency;
        return rising && age<=650 && start>=armedAt?start:null;
    }
    public bool Ready(long now)=>armed&&Fresh(now);
    public static int Test(){
        var g=new GateState();
        if(g.Arm(100))return 10;
        g.Accept("G1,1,1,0,0,0,3900,-80",200,60);
        if(!g.Arm(250))return 11;
        if(g.Accept("G1,1,3,1,1,162,3900,-80",1222,60)!=1000)return 12;
        if(g.Accept("G1,1,4,1,1,312,3900,-80",1372,60)!=null || g.Arm(1400))return 13;
        g.Accept("G1,1,5,1,0,410,3900,-80",1470,60);
        if(!g.Arm(1500)||g.Accept("G1,2,1,1,1,12,3900,-80",1600,60)!=null||g.Ready(1600))return 14;
        if(g.Fresh(8000))return 15;
        return 0;
    }
}
