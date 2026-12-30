using System;
using System.Collections.Generic;
using System.IO;

namespace AfricaSim;

// Align the actual route used for pricing, duration and dispatch at campaign creation.
// Old campaigns retain their own saved geometry and timetables.
public static class RouteArchive
{
    public sealed record Match(float AccessA,float AccessB,List<double[]> Points);
    public static readonly Dictionary<int,Match> Lines=new();
    public static void Load(string path){
        Lines.Clear();
        if(!File.Exists(path))return;
        using var r=new BinaryReader(File.OpenRead(path));
        if(r.ReadUInt32()!=0x31524241)throw new InvalidDataException("Corridor header");
        int n=r.ReadInt32();
        for(int i=0;i<n;i++){
            int id=r.ReadInt32();
            var a=r.ReadSingle();var b=r.ReadSingle();
            int m=r.ReadInt32();
            if(m<1||m>1000000)throw new InvalidDataException("Corridor size");
            var points=new List<double[]>(m);
            for(int k=0;k<m;k++)points.Add(new[]{(double)r.ReadSingle(),r.ReadSingle()});
            Lines.Add(id,new Match(a,b,points));
        }
    }
    public static void Apply(Link l,int index){
        if(l.Mode is "Road" or "Rail" && Lines.TryGetValue(index,out var route)){
            l.Via=route.Points;
            l.HistoricalRoute=true;
            l.TransferKm=route.AccessA+route.AccessB;
        }
    }
}
