using System;
using System.Runtime.InteropServices;
using System.Threading;

sealed class Ptz : IDisposable
{
    const string Lib="Processing.NDI.Lib.x64.dll";
    [DllImport(Lib)] static extern byte NDIlib_recv_ptz_is_supported(nint rx);
    [DllImport(Lib)] static extern byte NDIlib_recv_ptz_pan_tilt_speed(nint rx,float x,float y);
    [DllImport(Lib)] static extern byte NDIlib_recv_ptz_zoom_speed(nint rx,float z);
    readonly object gate=new();
    readonly Timer watchdog;
    nint receiver;
    long last;
    bool zoom;
    public bool Active{get{lock(gate)return receiver!=0;}}
    public Ptz(){
        watchdog=new Timer(_=>{
            lock(gate)if(receiver!=0 && Environment.TickCount64-last>450)Stop();
        },null,100,100);
    }
    public bool Enable(nint input){
        lock(gate){
            if(input==0 || NDIlib_recv_ptz_is_supported(input)==0)return false;
            receiver=input;last=Environment.TickCount64;
            return true;
        }
    }
    public void Move(float x,float y,float z,bool useZoom){
        lock(gate){
            if(receiver==0)return;
            if(NDIlib_recv_ptz_pan_tilt_speed(receiver,x,y)==0)throw new Exception("PTZ movement rejected.");
            if(zoom || useZoom){
                zoom=true;
                if(NDIlib_recv_ptz_zoom_speed(receiver,z)==0)throw new Exception("Zoom rejected.");
                zoom=useZoom;
            }
            last=Environment.TickCount64;
        }
    }
    public void Stop(){
        lock(gate){
            if(receiver==0)return;
            try{NDIlib_recv_ptz_pan_tilt_speed(receiver,0,0);
                if(zoom)NDIlib_recv_ptz_zoom_speed(receiver,0);}
            finally{receiver=0;zoom=false;}
        }
    }
    public void Dispose(){ Stop();watchdog.Dispose(); }
}
