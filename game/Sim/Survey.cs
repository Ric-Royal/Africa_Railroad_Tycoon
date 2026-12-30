using System;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace AfricaSim;

// Strategic construction estimate. The regional grid backs up the finer terrain model.
public sealed class Survey
{
    public double Rise, High, SteepKm, WaterKm, Km, Factor=1;
    public double SlopeCost,BridgeCost,LandCost,WetKm,CityKm,ForestKm;
    public int Crossings;
    public readonly List<float> Profile=new();
    public static byte[] Terrain;
    public static byte[] Ground { get; private set; }
    public const int Width=5701, Height=4801;
    public static readonly string[] Classes={"Unknown","Cropland","Mixed farms","Woodland","Scrub","Grassland","Sparse cover","Wetland","Built-up","Bare ground","Water","Ice"};
    public static readonly double[] Premium={0,.055,.08,.19,.04,0,.03,.63,.48,.07,.9,.9};
    public static void LoadGround(Stream source)
    {
        var buf=new byte[Width*Height*3];
        using var gzip=new GZipStream(source,CompressionMode.Decompress);
        gzip.ReadExactly(buf);
        if(gzip.ReadByte()!=-1)throw new InvalidDataException("Invalid elevation data");
        Ground=buf;
    }
    public static int Elevation(int i)=>BinaryPrimitives.ReadInt16LittleEndian(Ground.AsSpan(i*3,2));
    public static int Cover(int i)=>Ground[3*i+2]&127;
    public static (double Z,int Land,bool River,double Slope) Sample(double lon,double lat)
    {
        double x=(lon+30)*60,y=(40-lat)*60;
        if(Ground==null||x<0||x>Width-1||y<0||y>Height-1) {
            var v=Read(lon,lat);
            return (v.z,(v.water&3)!=0?10:0,(v.water&4)!=0,0);
        }
        int j=Math.Min(Height-2,(int)y),i=Math.Min(Width-2,(int)x),idx=j*Width+i;
        double dx=x-i,dy=y-j;
        int a=Elevation(idx),b=Elevation(idx+1),c=Elevation(idx+Width),d=Elevation(idx+Width+1);
        int p=(int)Math.Round(y)*Width+(int)Math.Round(x);
        double ew=((b-a)*(1-dy)+(d-c)*dy)/Math.Cos(lat*Math.PI/180),ns=(c-a)*(1-dx)+(d-b)*dx;
        return (((1-dx)*a+dx*b)*(1-dy)+((1-dx)*c+dx*d)*dy,Cover(p),(Ground[p*3+2]&128)!=0,Math.Sqrt(ew*ew+ns*ns)/18.5325);
    }
    public static double SiteFactor(double lon,double lat,string type)
    {
        if(Ground==null)return 1;
        var s=Sample(lon,lat);
        return 1+Math.Min(.75,s.Slope*(type=="Airport"?.12:.065))+(s.River?.13:0)+
            (s.Land==10&&type=="Port"?.1:Premium[s.Land]*.72);
    }
    static (double z,byte water) Read(double lon,double lat)
    {
        double x=(lon+30)*12,y=(40-lat)*12;
        if(Terrain==null||x<0||x>1140||y<0||y>960)return (0,0);
        int i=Math.Min(1139,(int)x),j=Math.Min(959,(int)y);
        int pos=(j*1141+i)*3;
        static double Ground(int offset)=>BinaryPrimitives.ReadInt16LittleEndian(Terrain.AsSpan(offset,2));
        double dx=x-i,dy=y-j;
        double a=Ground(pos)*(1-dx)+Ground(pos+3)*dx;
        double b=Ground(pos+3423)*(1-dx)+Ground(pos+3426)*dx;
        return (a*(1-dy)+b*dy,Terrain[((int)Math.Round(y)*1141+(int)Math.Round(x))*3+2]);
    }
    public static Survey For(City a,City b,List<double[]> via,string mode)
    {
        var scan=new Survey();
        if((Terrain==null&&Ground==null)||mode is "Air" or "Sea")return scan;
        double lon=a.Lon,lat=a.Lat;
        var lastPoint=Sample(lon,lat);
        double prev=lastPoint.Z;
        bool wet=lastPoint.River||lastPoint.Land==10;
        if(wet)scan.Crossings++;
        int previousLand=lastPoint.Land;
        scan.High=prev;
        scan.Profile.Add((float)prev);
        for(int i=0;i<=(via?.Count??0);i++){
            double x=via!=null&&i<via.Count?via[i][0]:b.Lon;
            double y=via!=null&&i<via.Count?via[i][1]:b.Lat;
            double dist=111.195*Math.Sqrt(Math.Pow((x-lon)*Math.Cos((y+lat)*Math.PI/360),2)+Math.Pow(y-lat,2));
            int samples=Math.Clamp((int)Math.Ceiling(dist/(Ground==null?5.5:1.05)),1,14000);
            double step=dist/samples;
            for(int j=1;j<=samples;j++){
                double f=(double)j/samples;
                var (z,land,river,slope)=Sample(lon+(x-lon)*f,lat+(y-lat)*f);
                bool water=river||land==10;
                scan.Km+=step;
                scan.Profile.Add((float)z);
                scan.High=Math.Max(scan.High,z);
                if(!wet&&water)scan.Crossings++;
                if(water)scan.WaterKm+=step*.5;
                if(wet)scan.WaterKm+=step*.5;
                void Apply(int k){
                    if(k==7)scan.WetKm+=step*.5;
                    if(k==3)scan.ForestKm+=step*.5;
                    if(k==8)scan.CityKm+=step*.5;
                    if(k!=10)scan.LandCost+=step*.5*Premium[k];
                }
                Apply(previousLand);Apply(land);previousLand=land;
                if(!wet&&!water){
                    scan.Rise+=Math.Abs(z-prev);
                    if(Math.Abs(z-prev)>step*18)scan.SteepKm+=step;
                }
                prev=z;wet=water;
            }
            lon=x;lat=y;
        }
        double scale=(mode=="Rail"?1:mode=="Road"?.71:.54)/Math.Max(.5,scan.Km);
        scan.SlopeCost=(scan.Rise/70+scan.SteepKm*1.25)*scale;
        scan.BridgeCost=(scan.WaterKm*2.45+scan.Crossings*3)*scale;
        scan.LandCost*=scale;
        scan.Factor+=scan.SlopeCost+scan.BridgeCost+scan.LandCost;
        return scan;
    }
}
