using AfricaSim;
using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

internal static class TerrainTests
{
    static City CityAt(string name,double x,double y)=>new(){Name=name,Lon=x,Lat=y};
    static double Km(double x,double y,double lon,double lat){
        double r=Math.PI/180;
        double dx=Math.Sin((lon-x)*r*.5),dy=Math.Sin((lat-y)*r*.5);
        return 12742*Math.Asin(Math.Sqrt(dy*dy+dx*dx*Math.Cos(lat*r)*Math.Cos(y*r)));
    }
    static bool Check(City a,City b,string mode,bool? expected=null)
    {
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        var clock=Stopwatch.StartNew();
        var (via,msg)=TerrainPlanner.Plan(a,b,mode);
        clock.Stop();
        var allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Console.WriteLine($"{clock.Elapsed.TotalMilliseconds,6:0.0} ms {allocated/1e6,4:0.0} MB  {a.Name} → {b.Name} {mode}   {msg}");
        if(expected!=null&&expected!=(via!=null))throw new Exception("Unexpected terrain result for "+a.Name+" to "+b.Name);
        if(via==null)return false;
        if(via.Count is <=0 or >200)throw new Exception("Bad shape count");
        var direct=Survey.For(a,b,null,mode);
        var detour=Survey.For(a,b,via,mode);
        double cost=direct.Factor*Km(a.Lon,a.Lat,b.Lon,b.Lat);
        double x=a.Lon,y=a.Lat,len=0;
        foreach(var p in via.Append(new double[]{b.Lon,b.Lat})){
            if(p.Length!=2||!double.IsFinite(p[0])||!double.IsFinite(p[1]))throw new Exception("Bad coordinates");
            double leg=Km(x,y,p[0],p[1]);
            if(leg<.0001)throw new Exception("Degenerate leg");
            len+=leg;
            for(double step=.39;step<leg;step+=.39){
                double lon=x+(p[0]-x)*step/leg,lat=y+(p[1]-y)*step/leg;
                var s=Survey.Sample(lon,lat);
                if(s.Land==10&&!s.River&&Km(a.Lon,a.Lat,lon,lat)>2.5&&Km(b.Lon,b.Lat,lon,lat)>2.5)
                    throw new Exception($"Open water at {lon},{lat}");
            }
            x=p[0];y=p[1];
        }
        if(!(detour.Factor*len<cost))throw new Exception("No saving over direct");
        return true;
    }
    public static void Run(string ground)
    {
        var west=CityAt("West",10,1);
        var east=CityAt("East",12,1);
        Check(west,east,"Rail",false);
        Survey.Terrain=new byte[1141*961*3];
        Check(west,east,"Rail",false);
        for(int j=465;j<=471;j++){
            int index=(j*1141+492)*3;
            Survey.Terrain[index+1]=6;
        }
        foreach(string mode in new[]{"Rail","Road","Pipe"})Check(west,east,mode,true);
        for(int j=0;j<961;j++)Survey.Terrain[(j*1141+492)*3+2]=1;
        Check(west,east,"Road",false);
        Survey.Terrain=null;
        if(!File.Exists(ground))return;
        using(var file=File.OpenRead(ground))Survey.LoadGround(file);
        var n=CityAt("Nairobi",36.82,-1.29);
        var m=CityAt("Mombasa",39.652,-4.065);
        var z=CityAt("Zanzibar",39.19,-6.16);
        var k=CityAt("Kisumu",34.75,-.10);
        var v=CityAt("Naivasha",36.43,-.72);
        foreach(string mode in new[]{"Rail","Road","Pipe"}){
            Check(n,m,mode);
            Check(n,k,mode);
            Check(n,v,mode);
            Check(m,z,mode,false);
        }
        Check(CityAt("Lagos",3.38,6.5),CityAt("Abuja",7.49,9.06),"Rail");
        Check(CityAt("Addis Ababa",38.76,9),CityAt("Djibouti",43.15,11.57),"Rail");
        Check(CityAt("Cairo",31.24,30.04),CityAt("Alexandria",29.92,31.2),"Rail");
        Check(CityAt("Cape Town",18.42,-33.93),CityAt("Durban",31.02,-29.86),"Rail");
        Check(CityAt("Dakar",-17.46,14.71),CityAt("Accra",-.19,5.61),"Road");
        Check(n,m,"Sea",false);
        Check(n,n,"Rail",false);
        Check(n,CityAt("Dakar",-17.46,14.71),"Pipe",false);
    }
}
