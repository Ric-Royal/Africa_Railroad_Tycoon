using Godot;
using System;
using System.Linq;
using AfricaSim;

public partial class Main
{
    bool locator=true;
    void Locator(Link l,Shipment train,TrainReading r){
        Btn(1165,105,191,52,locator?"Hide position":"Show position",()=>locator=!locator,3);
        if(!locator)return;
        Box(1165,170,411,256,Shade(Dark,.92f),10,Edge);
        var shape=paths[l.Id];
        var bounds=shape.Bounds;
        float scale=Math.Min(342/Math.Max(.00001f,bounds.Size.X),113/Math.Max(.00001f,bounds.Size.Y));
        Vector2 Point(Vector2 q)=>new Vector2(1371,283)+(q-bounds.GetCenter())*scale;
        Cap(1186,202,train==null?"Service overview":"Freight position",Gold);
        T(1554,202,N(l.Km)+" km",17,Pale,bold,2);
        var line=shape.Points.Select(Point).ToArray();
        if(shape.HasTransfers){
            var a=Point(L(cities[l.A]));var b=Point(L(cities[l.B]));
            if(a.DistanceTo(line[0])>=2)DrawDashedLine(a,line[0],Dust,2,4);
            if(b.DistanceTo(line[^1])>=2)DrawDashedLine(b,line[^1],Dust,2,4);
        }
        DrawPolyline(line,Edge,7,true);DrawPolyline(line,Pale,2,true);
        if(l.Mode=="Rail"){
            var blocks=sim.Signals(l.Id,frac);
            foreach(var b in blocks){
                var v=Point(shape.At(.5*(b.Start+b.End),out float dir));
                DrawCircle(v,5,Dark);
                DrawCircle(v,3.4f,Lamp(train?.From==l.B?b.AspectB:b.AspectA));
            }
        }
        DrawCircle(line[0],6,Mint);DrawCircle(line[^1],6,Gold);
        T(1186,364,l.A,16,Mint,bold,0,168);
        T(1554,364,l.B,16,Gold,bold,2,168);
        if(train==null){T(1186,402,"Waiting for booked freight",17,Dust);return;}
        double f=r?.Progress??Math.Clamp(train.Progress+frac/Math.Max(1,train.Days),0,1);
        Vector2 p=shape.At(train.From==l.A?f:1-f,out _),mark=Point(p);
        DrawCircle(mark,8,Dark);DrawCircle(mark,6,White);DrawCircle(mark,3,Red);
        bool available=p.X>=-30&&p.X<=64.96f&&Math.Abs(p.Y)<39.95&&l.Mode is "Rail" or "Road" or "Pipe";
        T(1186,403,$"{-p.Y:0.000}°   {p.X:0.000}°",16,Pale,mono);
        Btn(1386,377,166,37,"3D district",available?()=>OpenDistrict(p):null,5,"Inspect the current position on the 2020 ground map");
    }
}
