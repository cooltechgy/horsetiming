#ifdef NDEBUG
#undef NDEBUG
#endif
#include "Timing.h"
#include <cassert>
int main(){
    Timing t;
    t.delay=80;
    t.arm();
    t.gateFrame(true,100);
    t.gateFrame(false,116);
    assert(t.phase==Timing::Armed);
    t.gateFrame(true,200);
    t.gateFrame(true,216);
    assert(t.start==200);
    assert(!t.finishFrame(true,500));
    assert(!t.finishFrame(true,72380));
    assert(t.finishFrame(true,72396));
    assert(!t.finishFrame(true,72412));
    t.finishFrame(false,72500);
    t.finishFrame(false,72516);
    t.finishFrame(true,72600);
    assert(t.finishFrame(true,72616));
    assert(t.marks.back()==72320 && t.display(80000)=="01:12.100");
    t.arm();
    assert(t.marks.empty() && t.display(80000)=="00:00.000");
}
