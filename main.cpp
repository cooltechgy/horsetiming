#include "Timing.h"
#include <Processing.NDI.Lib.h>
#include <opencv2/opencv.hpp>
#include <chrono>
#include <iostream>
#include <fstream>
#include <filesystem>
#include <thread>
#include <mutex>
#include <atomic>
#include <memory>

using namespace cv;
using namespace std;
long long clockMs(){
    return chrono::duration_cast<chrono::milliseconds>(chrono::steady_clock::now().time_since_epoch()).count();
}

struct Shot { Mat image; long long time=0; };
struct Camera {
    NDIlib_recv_instance_t rx{};
    mutex lock;
    Shot latest;
    atomic<bool> stop{false};
    thread worker;
    Camera(const string& name){
        NDIlib_recv_create_v3_t cfg{};
        cfg.source_to_connect_to.p_ndi_name=name.c_str();
        cfg.color_format=NDIlib_recv_color_format_BGRX_BGRA;
        cfg.allow_video_fields=false;
        rx=NDIlib_recv_create_v3(&cfg);
        if(!rx) throw runtime_error("Receiver creation failed");
        worker=thread([this]{
            while(!stop){
                NDIlib_video_frame_v2_t f{};
                if(NDIlib_recv_capture_v2(rx,&f,nullptr,nullptr,100)!=NDIlib_frame_type_video) continue;
                Shot s;
                s.time=clockMs();
                if(f.p_data && f.xres>0 && f.yres>0 && f.line_stride_in_bytes>=4*f.xres){
                    Mat frame(f.yres,f.xres,CV_8UC4,f.p_data,f.line_stride_in_bytes);
                    Mat small;
                    resize(frame,small,Size(800,450));
                    cvtColor(small,s.image,COLOR_BGRA2BGR);
                    lock_guard<mutex> guard(lock);
                    latest=s;
                }
                NDIlib_recv_free_video_v2(rx,&f);
            }
        });
    }
    Shot read(){ lock_guard<mutex> guard(lock); return latest; }
    ~Camera(){ stop=true; worker.join(); NDIlib_recv_destroy(rx); }
};

struct Region {
    Rect box;
    Mat reference;
    long long seen=0;
    Mat gray(const Shot& s){
        Mat g;
        cvtColor(s.image(box),g,COLOR_BGR2GRAY);
        GaussianBlur(g,g,Size(5,5),0);
        return g;
    }
    void sample(const Shot& s){ reference=gray(s); seen=s.time; }
    bool changed(const Shot& s,int percent){
        seen=s.time;
        Mat diff;
        absdiff(gray(s),reference,diff);
        return countNonZero(diff>35)*100 >= percent*box.area();
    }
};

void label(Mat& frame,string message,Point p,double scale=0.65){
    putText(frame,message,p,FONT_HERSHEY_SIMPLEX,scale,Scalar(255,255,255,255),2,LINE_AA);
}

int run(){
    NDIlib_find_create_t options{};
    auto finder=NDIlib_find_create_v2(&options);
    if(!finder) return 1;
    vector<string> names;
    while(names.empty()){
        cout<<"Scanning NDI for 4 seconds...\n";
        this_thread::sleep_for(chrono::seconds(4));
        uint32_t count=0;
        auto list=NDIlib_find_get_current_sources(finder,&count);
        for(uint32_t i=0;i<count;i++){
            names.emplace_back(list[i].p_ndi_name);
            cout<<i<<"  "<<names.back()<<endl;
        }
    }
    NDIlib_find_destroy(finder);
    size_t a,b;
    int race;
    Timing t;
    cout<<"Gate index, finish index, race number, finish delay ms, minimum race seconds: ";
    int seconds;
    if(!(cin>>a>>b>>race>>t.delay>>seconds) || a>=names.size() || b>=names.size() || seconds<0 || race<1) return 1;
    t.minimum=1000LL*seconds;
    auto gate=make_shared<Camera>(names[a]);
    auto finish=a==b?gate:make_shared<Camera>(names[b]);
    NDIlib_send_create_t config{};
    config.p_ndi_name="GHR Race Timer";
    config.clock_video=false;
    config.clock_audio=false;
    auto sender=NDIlib_send_create(&config);
    if(!sender) return 1;
    const string window="GHR Timing";
    namedWindow(window,WINDOW_NORMAL);
    resizeWindow(window,1280,520);
    createTrackbar("Gate %",window,nullptr,100);
    createTrackbar("Finish %",window,nullptr,100);
    setTrackbarPos("Gate %",window,20);
    setTrackbarPos("Finish %",window,12);
    Region g{{200,135,400,150}},f{{396,80,8,300}};
    string folder;
    long long lastSend=-100;
    bool visible=false;
    string status="G gate area   F finish strip   A arm";
    const string phases[]={"IDLE","ARMED","RUNNING","DONE"};
    while(true){
        Shot x=gate->read(),y=finish->read();
        auto now=clockMs();
        bool good=!x.image.empty() && !y.image.empty() && now-x.time<500 && now-y.time<500;
        if(!good && t.phase==Timing::Armed){ t.phase=Timing::Idle; status="Signal lost - rearm"; }
        if(!good && t.phase==Timing::Running){ t.phase=Timing::Done; status="Signal lost - review race"; }
        auto save=[&](string type,long long ms,const Mat& img){
            string id=type+"-"+to_string(ms);
            ofstream log(folder+"/events.csv",ios::app);
            log<<type<<","<<ms<<","<<t.marks.size()<<"\n";
            log.flush();
            if(!log || !imwrite(folder+"/"+id+".jpg",img)) throw runtime_error("Cannot save evidence");
            status=id;
            cout<<status<<endl;
        };
        if(good && t.phase==Timing::Armed && x.time!=g.seen){
            t.gateFrame(g.changed(x,max(1,getTrackbarPos("Gate %",window))),x.time);
            if(t.phase==Timing::Running) save("gate",0,x.image);
        }
        if(good && t.phase==Timing::Running && y.time!=f.seen){
            if(t.finishFrame(f.changed(y,max(1,getTrackbarPos("Finish %",window))),y.time))
                save("crossing",t.marks.back(),y.image);
        }
        Mat ui(560,1600,CV_8UC3,Scalar(38,23,13));
        if(!x.image.empty()) x.image.copyTo(ui(Rect(0,0,800,450)));
        if(!y.image.empty()) y.image.copyTo(ui(Rect(800,0,800,450)));
        rectangle(ui,g.box,Scalar(40,230,255),2);
        rectangle(ui,f.box+Point(800,0),Scalar(50,255,100),2);
        label(ui,"GATE",{18,32});
        label(ui,"FINISH",{820,32});
        label(ui,"RACE "+to_string(race)+"    "+phases[t.phase]+"    "+t.display(now)+"    Marks "+to_string(t.marks.size())+(visible?"    ON AIR":"    HIDDEN"),{20,484},0.9);
        label(ui,good?status:"Waiting for both video signals",{20,516});
        label(ui,"G / F select   A arm   S start   M mark   E end   R reset   O overlay   Q quit",{20,546});
        imshow(window,ui);
        if(now-lastSend>=33){
            Mat out=Mat::zeros(1080,1920,CV_8UC4);
            if(visible && (t.phase==Timing::Running || !t.marks.empty())){
                rectangle(out,Rect(1440,60,420,132),Scalar(40,22,10,245),FILLED);
                label(out,"RACE "+to_string(race)+"   PROVISIONAL",{1460,100},0.85);
                label(out,t.display(now),{1460,170},1.8);
            }
            NDIlib_video_frame_v2_t v{};
            v.xres=1920; v.yres=1080; v.FourCC=NDIlib_FourCC_type_BGRA;
            v.frame_rate_N=30; v.frame_rate_D=1;
            v.picture_aspect_ratio=16.f/9;
            v.frame_format_type=NDIlib_frame_format_type_progressive;
            v.p_data=out.data; v.line_stride_in_bytes=1920*4;
            NDIlib_send_send_video_v2(sender,&v);
            lastSend=now;
        }
        int key=waitKey(1);
        if(key=='q'||getWindowProperty(window,WND_PROP_VISIBLE)<1) break;
        if(key=='o') visible=!visible;
        if(key=='r'){ t=Timing{Timing::Idle,{},{},0,t.delay,t.minimum,{}}; visible=false; status="Reset"; }
        if(key=='e' && t.phase==Timing::Running) t.phase=Timing::Done;
        if(!good) continue;
        if(t.phase==Timing::Idle && (key=='g'||key=='f')){
            Rect box=selectROI("Select and press Enter",key=='g'?x.image:y.image,false,false);
            destroyWindow("Select and press Enter");
            if(box.area()>0) (key=='g'?g:f).box=box;
        }
        if(key=='a' && t.phase==Timing::Idle){
            folder="Race-"+to_string(race)+"-"+to_string(chrono::system_clock::now().time_since_epoch().count());
            filesystem::create_directory(folder);
            ofstream(folder+"/events.csv")<<"event,elapsed_ms,mark_number\n";
            g.sample(x); f.sample(y); t.arm(); status="Watching gate";
        }
        if(key=='s' && t.phase==Timing::Armed){ t.begin(clockMs()); save("manual-start",0,x.image); }
        if(key=='m' && t.mark(clockMs()-t.start)) save("manual",t.marks.back(),y.image);
    }
    NDIlib_send_destroy(sender);
    return 0;
}
int main(){
    if(!NDIlib_initialize()) return 1;
    int result=1;
    try { result=run(); }
    catch(const exception& e){ cerr<<e.what()<<endl; }
    NDIlib_destroy();
    return result;
}
