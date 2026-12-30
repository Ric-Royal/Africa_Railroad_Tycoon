using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using AfricaSim;
using Godot;

static City Site(string name,double x,double y)=>new(){Name=name,Lon=x,Lat=y,Country="Kenya"};
static void Require(bool ok,string note){if(!ok)throw new Exception(note);}
static List<double[]> Check(RoadTiles major,RoadTiles detail,City a,City b,string mode,bool? expect=null)
{
    long bytes=GC.GetAllocatedBytesForCurrentThread();
    var sw=Stopwatch.StartNew();
    var (via,msg)=RoutePlanner.Trace(major,detail,a,b,mode);
    sw.Stop();
    long size=GC.GetAllocatedBytesForCurrentThread()-bytes;
    Console.WriteLine($"{sw.Elapsed.TotalMilliseconds,6:0.0} ms  {size/1e6,5:0.0} MB  {a.Name} → {b.Name} {mode}  points {via?.Count??0}   {msg}");
    if(expect!=null)Require((via!=null)==expect,$"Unexpected result: {a.Name} → {b.Name} {mode}");
    if(via!=null){
        Require(via.Count is >0 and <=200,"Point count");
        Require(via.All(p=>p.Length==2&&Math.Abs(p[0])<66&&Math.Abs(p[1])<41&&!(p[0]==a.Lon&&p[1]==a.Lat)&&!(p[0]==b.Lon&&p[1]==b.Lat)),"Malformed points");
    }
    return via;
}
var folder=args[0];
if(File.Exists(Path.Combine(folder,"network_main.bin"))){
    using var main=new RoadTiles(Path.Combine(folder,"network_main.bin"));
    using var all=new RoadTiles(Path.Combine(folder,"network.bin"));
    var n=Site("Nairobi",36.82,-1.29);
    var m=Site("Mombasa",39.652,-4.065);
    var v=Site("Naivasha",36.43,-.72);
    var k=Site("Kisumu",34.75,-.10);
    var custom=Site("Custom",36.928,-1.3214);
    foreach(var mode in new[]{"Rail","Road"}){
        var route=Check(main,all,n,m,mode,true);
        if(route!=null)Require(route.All(p=>p[1]<0&&p[0]>35),"Bad lon/lat or sign");
        Check(main,all,m,n,mode,true);
        Check(main,all,n,v,mode,true);
        Check(main,all,n,k,mode,true);
        Check(main,all,n,custom,mode,true);
        Check(main,all,custom,n,mode,true);
    }
    Check(main,all,m,n,"Air",false);
    Check(main,all,n,n,"Road",false);
    Check(main,all,m,Site("Cape Verde",-23.5,15),"Road",false);
    Check(null,null,n,k,"Road",false);
    Check(main,all,n,Site("Indian Ocean",42,-7),"Rail",false);
    if(new FileInfo(Path.Combine(folder,"network.bin")).Length>90000000){
        var pairs=new[]{
            (Site("Cairo",31.24,30.04), Site("Alexandria",29.92,31.2)),
            (Site("Johannesburg",28.05,-26.2), Site("Pretoria",28.19,-25.74)),
            (Site("Casablanca",-7.62,33.59), Site("Rabat",-6.84,34.02)),
            (Site("Accra",-.19,5.61), Site("Tema",.01,5.67)),
            (Site("Douala",9.71,4.04), Site("Yaoundé",11.52,3.87)),
            (Site("Kampala",32.58,.31),Site("Jinja",33.2,.43))
        };
        foreach(var mode in new[]{"Rail","Road"}){
            foreach(var (a,b) in pairs) Check(main,all,a,b,mode,true);
        }
    }
}

// A tiny single-tile network with an interior projection, a one-way road
// and a crossing rail segment without a shared vertex.
var temp=Path.GetTempFileName();
try{
    using(var w=new BinaryWriter(File.Create(temp))){
        w.Write(0x314e4641);w.Write(1);w.Write((short)0);w.Write((short)0);w.Write(20);w.Write(0);
        void Way(byte grade,byte flags,params (float x,float y)[] pts){
            w.Write(grade);w.Write(flags);w.Write((ushort)pts.Length);
            foreach(var p in pts){w.Write((ushort)Math.Round(65535*p.x*4));w.Write((ushort)Math.Round(65535*p.y*4));}
        }
        Way(3,4,(.01f,.03f),(.18f,.03f));
        Way(0,0,(.01f,.10f),(.18f,.10f));
        Way(0,0,(.10f,.04f),(.10f,.22f));
        Way(1,32,(.18f,.10f),(.18f,.18f));
        int size=(int)w.BaseStream.Position-20;w.BaseStream.Position=16;w.Write(size);
    }
    using var data=new RoadTiles(temp);
    var a=Site("One",.04,.03);
    var b=Site("Two",.17,.03);
    Check(data,null,a,b,"Road",true);
    Check(data,null,b,a,"Road",false);
    Check(data,null,Site("West",.01,.10),Site("North",.10,.22),"Rail",false);
    Check(null,data,Site("West",.01,.10),Site("Siding",.18,.18),"Rail",true);
}finally{File.Delete(temp);}
TerrainTests.Run(args[1]);
Console.WriteLine("Planner checks passed.");
