using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;

static unsafe class Ndi
{
    const string Lib="Processing.NDI.Lib.x64.dll";
    struct Finder { public byte ShowLocal; public nint Groups,ExtraIPs; }
    public struct Source { public nint Name,Url; }
    public struct Options { public Source Input; public int Color,Bandwidth; public byte Fields; public nint Name; }
    public struct Output { public nint Name,Groups; public byte Video,Audio; }
    public struct Frame
    {
        public int Width,Height,Format,N,D;
        public float Aspect;
        public int Scan;
        public long Code;
        public nint Data;
        public int Stride;
        public nint Meta;
        public long Timestamp;
    }
    [DllImport(Lib)] static extern byte NDIlib_initialize();
    [DllImport(Lib)] public static extern void NDIlib_destroy();
    [DllImport(Lib)] static extern nint NDIlib_find_create_v2(ref Finder config);
    [DllImport(Lib)] static extern nint NDIlib_find_get_current_sources(nint finder,out uint count);
    [DllImport(Lib)] public static extern void NDIlib_find_destroy(nint finder);
    [DllImport(Lib)] static extern nint NDIlib_recv_create_v3(ref Options config);
    [DllImport(Lib)] static extern int NDIlib_recv_capture_v2(nint rx,out Frame frame,nint audio,nint meta,uint timeout);
    [DllImport(Lib)] static extern void NDIlib_recv_free_video_v2(nint rx,ref Frame frame);
    [DllImport(Lib)] public static extern void NDIlib_recv_destroy(nint rx);
    [DllImport(Lib)] static extern nint NDIlib_send_create(ref Output config);
    [DllImport(Lib)] static extern void NDIlib_send_send_video_v2(nint tx,ref Frame frame);
    [DllImport(Lib)] public static extern void NDIlib_send_destroy(nint tx);

    public static nint Init()
    {
        string root=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        foreach(string? dir in new[]{AppContext.BaseDirectory,Environment.GetEnvironmentVariable("NDI_RUNTIME_DIR_V6"),
            Path.Combine(root,@"NDI\NDI 6 Runtime\v6"),Path.Combine(root,@"NDI\NDI 6 Runtime"),
            Path.Combine(Environment.GetEnvironmentVariable("NDI_SDK_DIR_V6") ?? Path.Combine(root,@"NDI\NDI 6 SDK"),@"Bin\x64"),Path.Combine(root,@"NDI\NDI 6 SDK\Bin\x64"),
            Path.Combine(root,@"NDI\NDI 6 SDK\Redist\x64")})
        {
            if(dir!=null && NativeLibrary.TryLoad(Path.Combine(dir,Lib),out var handle)){
                NativeLibrary.SetDllImportResolver(typeof(Ndi).Assembly,(name,_,_)=>name==Lib?handle:0);
                break;
            }
        }
        if(NDIlib_initialize()==0) throw new Exception("NDI initialization failed");
        var config=new Finder{ShowLocal=1};
        return NDIlib_find_create_v2(ref config);
    }
    public static List<string> Sources(nint finder)
    {
        Source* ptr=(Source*)NDIlib_find_get_current_sources(finder,out uint count);
        var names=new List<string>();
        for(int i=0;i<count;i++)
            if(Marshal.PtrToStringUTF8(ptr[i].Name) is string s && !s.Contains("GHR Race Timer")) names.Add(s);
        return names;
    }
    public static nint Open(string name,bool send=false)
    {
        var ptr=Marshal.StringToCoTaskMemUTF8(name);
        try{
            var cfg=new Options{Input=new Source{Name=ptr},Color=0,Bandwidth=100};
            var output=new Output{Name=ptr};
            return send?NDIlib_send_create(ref output):NDIlib_recv_create_v3(ref cfg);
        }finally{Marshal.FreeCoTaskMem(ptr);}
    }
    public static bool Read(nint rx,byte[] pixels)
    {
        if(rx==0 || NDIlib_recv_capture_v2(rx,out var f,0,0,0)!=1) return false;
        try{
            if(f.Width<=0 || f.Height<=0 || f.Stride<4*f.Width || f.Data==0) return false;
            fixed(byte* dst=pixels)
            for(int y=0;y<360;y++){
                int* row=(int*)((byte*)f.Data+(y*f.Height/360)*f.Stride);
                for(int x=0;x<640;x++) ((int*)dst)[640*y+x]=row[x*f.Width/640];
            }
            return true;
        }finally{ NDIlib_recv_free_video_v2(rx,ref f); }
    }
    public static void Send(nint tx,byte[] pixels)
    {
        fixed(byte* ptr=pixels){
            var f=new Frame{Width=1920,Height=1080,Stride=7680,Format=0x41524742,N=30,D=1,
                Aspect=16f/9,Scan=1,Code=long.MaxValue,Data=(nint)ptr};
            NDIlib_send_send_video_v2(tx,ref f);
        }
    }
}
