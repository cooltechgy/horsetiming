using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

record Box(float X,float Y,float W,float H,float Score)
{
    public bool Contains(double x,double y)=>Math.Abs(X-x)<=W/2 && Math.Abs(Y-y)<=H/2;
    public float Overlap(Box b){
        float Span(float a,float w,float c,float h)=>Math.Max(0,Math.Min(a+w/2,c+h/2)-Math.Max(a-w/2,c-h/2));
        float intersection=Span(X,W,b.X,b.W)*Span(Y,H,b.Y,b.H);
        return intersection/(W*H+b.W*b.H-intersection);
    }
}

class Detector : IDisposable
{
    readonly InferenceSession session;
    const int Size=416;
    readonly DenseTensor<float> input=new(new[]{1,3,Size,Size});
    public Detector(string path){
        using var settings=new SessionOptions{IntraOpNumThreads=Math.Clamp(Environment.ProcessorCount/2,1,4)};
        session=new InferenceSession(path,settings);
        input.Buffer.Span.Fill(114);
    }
    public List<Box> Predict(byte[] pixels,int category,float confidence){
        // YOLOX uses BGR, an unscaled byte range, and bottom padding.
        var data=input.Buffer.Span;
        for(int y=0;y<234;y++)
        for(int x=0;x<Size;x++){
            int src=4*((y*640/Size)*640+x*640/Size);
            for(int c=0;c<3;c++)data[(c*Size+y)*Size+x]=pixels[src+c];
        }
        using var result=session.Run(new[]{NamedOnnxValue.CreateFromTensor(session.InputMetadata.Keys.First(),input)});
        var output=result.First().AsTensor<float>();
        var candidates=new List<Box>();
        int i=0;
        foreach(int stride in new[]{8,16,32}){
            for(int y=0;y<Size/stride;y++)
            for(int x=0;x<Size/stride;x++,i++){
                if(output[0,i,4]<confidence)continue;
                int best=0;
                for(int k=1;k<80;k++)if(output[0,i,5+k]>output[0,i,5+best])best=k;
                if(!(category==80 ? best is 2 or 5 or 7 : best==category))continue;
                float score=output[0,i,4]*output[0,i,5+best];
                if(score<confidence)continue;
                float scale=stride*640f/Size;
                float cx=(output[0,i,0]+x)*scale,cy=(output[0,i,1]+y)*scale;
                float w=MathF.Exp(output[0,i,2])*scale,h=MathF.Exp(output[0,i,3])*scale;
                float left=Math.Max(0,cx-w/2),right=Math.Min(640,cx+w/2);
                float top=Math.Max(0,cy-h/2),bottom=Math.Min(360,cy+h/2);
                if(right-left>5 && bottom-top>5)candidates.Add(new((left+right)/2,(top+bottom)/2,right-left,bottom-top,score));
            }
        }
        var boxes=new List<Box>();
        foreach(var b in candidates.OrderByDescending(b=>b.Score))
            if(!boxes.Any(a=>a.Overlap(b)>.45f))boxes.Add(b);
        return boxes;
    }
    public void Dispose()=>session.Dispose();
}

class Follow
{
    public Box? Target;
    float vx,vy;
    public void Select(Box? target){ Target=target;vx=vy=0; }
    public bool Match(List<Box> boxes){
        if(Target is not Box t)return false;
        var predicted=t with { X=t.X+vx,Y=t.Y+vy };
        var matches=boxes.Where(b=>b.W/t.W is >.55f and <1.8f && b.H/t.H is >.55f and <1.8f)
            .Select(b=>(b,d:Math.Sqrt(Math.Pow(b.X-predicted.X,2)+Math.Pow(b.Y-predicted.Y,2))/Math.Max(45,t.W)+.35*(1-predicted.Overlap(b))))
            .OrderBy(p=>p.d).ToArray();
        if(matches.Length==0 || matches[0].d>1.1 || matches.Length>1 && matches[1].d-matches[0].d<.12)return false;
        var next=matches[0].b;
        vx=.5f*(vx+next.X-t.X);vy=.5f*(vy+next.Y-t.Y);
        Target=next;return true;
    }
    public (float pan,float tilt,float zoom) Drive(float speed,float size){
        if(Target is not Box b)return default;
        float Axis(float d)=>Math.Abs(d)<.08?0:Math.Clamp(d,-1,1)*speed;
        return (Axis((b.X+vx*.6f-320)/320),Axis((180-b.Y-vy*.6f)/180),
            size==0?0:Axis(size-b.W/640)*.5f);
    }
}
