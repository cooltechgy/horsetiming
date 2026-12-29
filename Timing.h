#pragma once
#include <vector>
#include <cstdio>
#include <string>

struct Edge {
    bool occupied=false;
    int count=0;
    long long first=0;
    bool update(bool active,long long now){
        if(active==occupied){ count=0; return false; }
        if(count++==0) first=now;
        if(count<2) return false;
        occupied=active;
        count=0;
        return occupied;
    }
};

struct Timing {
    enum Phase {Idle, Armed, Running, Done} phase=Idle;
    Edge gate,line;
    long long start=0, delay=0, minimum=10000;
    std::vector<long long> marks;
    void arm(){
        gate={}; line={}; marks.clear(); phase=Armed;
    }
    void begin(long long t){
        if(phase==Armed){ start=t; phase=Running; }
    }
    void gateFrame(bool active,long long t){
        if(phase==Armed && gate.update(active,t)) begin(gate.first);
    }
    bool mark(long long elapsed){
        if(phase!=Running || elapsed<=0 || (!marks.empty() && elapsed<=marks.back())) return false;
        marks.push_back(elapsed);
        return true;
    }
    bool finishFrame(bool active,long long t){
        if(phase!=Running || t-start-delay<minimum) return false;
        return line.update(active,t) && mark(line.first-start-delay);
    }
    std::string display(long long now) const {
        long long t=marks.empty()?(phase==Running?now-start:0):marks.front();
        char buf[64];
        std::snprintf(buf,sizeof buf,"%02lld:%02lld.%03lld",t/60000,t/1000%60,t%1000);
        return buf;
    }
};
