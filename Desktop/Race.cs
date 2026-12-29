using System;
using System.Collections.Generic;
using System.Windows;

class Race
{
    public long Start;
    public List<long> Marks=new();
    public bool Mark(long now,int delay){
        long t=now-Start-delay;
        if(t<=0 || (Marks.Count>0 && t<=Marks[^1]))return false;
        Marks.Add(t);return true;
    }
    public static string Format(long ms)=>$"{ms/60000:00}:{ms/1000%60:00}.{ms%1000:000}";
    public static int Test(){
        var edge=new Edge();
        if(edge.Update(true,1)||edge.Update(false,2)||edge.Update(true,3)||!edge.Update(true,4)||edge.First!=3||edge.Update(true,5)) return 1;
        var race=new Race{Start=200};
        if(!race.Mark(72380,80)||Format(race.Marks[0])!="01:12.100"||race.Mark(72380,80))return 2;
        byte[] a=new byte[2560],b=new byte[2560];
        a[4]=255;
        if(!Camera.Changed(a,b,new Int32Rect(0,0,2,1),50)||Camera.Changed(a,b,new Int32Rect(2,0,2,1),1))return 3;
        return 0;
    }
}
