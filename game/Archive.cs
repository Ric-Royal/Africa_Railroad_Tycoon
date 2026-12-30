using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.IO.Compression;
using AfricaSim;
using Godot;
using FileAccess=System.IO.FileAccess;

internal readonly record struct HistoricWay(byte Grade,byte Flags,Vector2[] Points);
internal readonly record struct PlaceName(Vector2 Point,string Name,string Type);
internal readonly record struct House(Vector2 Point,float Length,float Width,float Heading,byte Levels,byte Type);

// Four tiles per degree. Only the main network is consulted at a wide zoom.
internal sealed class RoadTiles:IDisposable
{
    readonly Dictionary<(int x,int y),(int offset,int length)> offsets=new();
    readonly Dictionary<(int,int),List<HistoricWay>> tiles=new();
    readonly Queue<((int,int)key,int size)> order=new();
    readonly FileStream source;
    int cost;
    public int Count=>offsets.Count;
    public RoadTiles(string path){
        if(!File.Exists(path))return;
        source=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536);
        using var r=new BinaryReader(source,System.Text.Encoding.UTF8,true);
        if(r.ReadUInt32()!=0x314e4641)throw new InvalidDataException("Network header");
        int n=r.ReadInt32();
        for(int j=0;j<n;j++){
            int x=r.ReadInt16(),y=r.ReadInt16();
            offsets[(x,y)]=(r.ReadInt32(),r.ReadInt32());
        }
    }
    public void Dispose()=>source?.Dispose();
    static ushort Word(ReadOnlySpan<byte> bytes,int offset)=>BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);
    public List<HistoricWay> Read(int x,int y){
        if(tiles.TryGetValue((x,y),out var existing))return existing;
        if(!offsets.TryGetValue((x,y),out var row))return null;
        var lines=new List<HistoricWay>();
        var buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(row.length);
        try{
            var bytes=buffer.AsSpan(0,row.length);
            source.Position=row.offset;
            source.ReadExactly(bytes);
            int i=0;
            while(i<bytes.Length){
                byte grade=bytes[i],flags=bytes[i+1];int n=Word(bytes,i+2);i+=4;
                var pts=new Vector2[n];
                for(int k=0;k<n;k++,i+=4)
                    pts[k]=new((x+Word(bytes,i)/65535f)/4,-(y+Word(bytes,i+2)/65535f)/4);
                lines.Add(new HistoricWay(grade,flags,pts));
            }
        }finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
        while(cost>35000000&&order.Count>0){var old=order.Dequeue();tiles.Remove(old.key);cost-=old.size;}
        tiles[(x,y)]=lines;order.Enqueue(((x,y),row.length));cost+=row.length;
        return lines;
    }
    public IEnumerable<HistoricWay> In(Rect2 bounds){
        for(int y=Math.Max(-160,(int)Math.Floor(-bounds.End.Y*4));y<=Math.Min(160,-bounds.Position.Y*4);y++)
        for(int x=Math.Max(-120,(int)Math.Floor(bounds.Position.X*4));x<=Math.Min(260,bounds.End.X*4);x++){
            var tile=Read(x,y);
            if(tile!=null)foreach(var w in tile)yield return w;
        }
    }
}

internal sealed class Neighbourhood
{
    readonly Dictionary<(int,int),List<PlaceName>> names=new();
    readonly Dictionary<(int,int),List<PlaceName>> markers=new();
    readonly Dictionary<(int,int),(long offset,int size)> urban=new(),polygons=new();
    readonly List<PlaceName> directory=new();
    readonly string houses,cover;
    readonly string landFile;
    readonly Dictionary<int,byte[]> patches=new();
    public IReadOnlyList<PlaceName> All=>directory;
    public int PlaceCount{get;private set;}
    public int BuildingCount{get;private set;}
    static (int,int) Key(Vector2 p)=>(Mathf.FloorToInt(p.X*10),Mathf.FloorToInt(p.Y*10));
    public Neighbourhood(string places,string houses,string cover){
        this.houses=houses;this.cover=cover;
        landFile=Path.Combine(Path.GetDirectoryName(houses),"urban.bin");
        void Index(string path,Dictionary<(int,int),(long,int)> dest){
            string file=Path.ChangeExtension(path,"idx");
            if(!File.Exists(file)||!File.Exists(path))return;
            using var r=new BinaryReader(File.OpenRead(file));
            long n=r.BaseStream.Length/12;
            for(int i=0;i<n;i++)dest[(r.ReadInt16(),r.ReadInt16())]=(r.ReadUInt32(),r.ReadInt32());
        }
        Index(houses,urban);Index(landFile,polygons);
        if(File.Exists(houses))BuildingCount=(int)(new FileInfo(houses).Length/16);
        string signals=Path.Combine(Path.GetDirectoryName(places),"signals.tsv");
        if(File.Exists(signals)){
            foreach(string row in File.ReadLines(signals)){
                var v=row.Split('\t');
                if(v.Length<3||!float.TryParse(v[0],out float x)||!float.TryParse(v[1],out float y))continue;
                var feature=new PlaceName(new Vector2(x,-y),v.Length>=4?v[3]:"",v[2]);
                var key=Key(feature.Point);
                if(!markers.TryGetValue(key,out var list))markers[key]=list=new();
                list.Add(feature);
            }
        }
        if(!File.Exists(places))return;
        foreach(var line in File.ReadLines(places)){
            var a=line.Split('\t');
            if(a.Length!=4||!float.TryParse(a[1],out float lon)||!float.TryParse(a[2],out float lat))continue;
            var h=new PlaceName(new Vector2(lon,-lat),a[0],a[3]);
            var key=Key(h.Point);
            if(!names.TryGetValue(key,out var list))names[key]=list=new();
            list.Add(h);directory.Add(h);PlaceCount++;
        }
    }
    public IEnumerable<PlaceName> Places(Rect2 bounds){
        var (a,b)=Key(bounds.Position);var (c,d)=Key(bounds.End);
        for(int x=a;x<=c;x++)for(int y=b;y<=d;y++)
            if(names.TryGetValue((x,y),out var ns))foreach(var p in ns)if(bounds.HasPoint(p.Point))yield return p;
    }
    public IEnumerable<PlaceName> Markers(Rect2 bounds){
        var (a,b)=Key(bounds.Position);var (c,d)=Key(bounds.End);
        for(int x=a;x<=c;x++)for(int y=b;y<=d;y++){
            if(markers.TryGetValue((x,y),out var ns))
                foreach(var p in ns)if(bounds.HasPoint(p.Point))yield return p;
        }
    }
    public IEnumerable<House> Structures(Rect2 bounds){
        if(urban.Count==0)yield break;
        using var r=new BinaryReader(new FileStream(houses,FileMode.Open,FileAccess.Read,FileShare.Read,65536));
        foreach(var tile in Cells(bounds)){
            if(!urban.TryGetValue(tile,out var region))continue;
            r.BaseStream.Position=region.offset;
            for(int i=0;i<region.size/16;i++){
                Vector2 p=new(r.ReadInt32()/10000000f,-r.ReadInt32()/10000000f);
                var h=new House(p,r.ReadUInt16()*.1f,r.ReadUInt16()*.1f,r.ReadUInt16()*Mathf.Pi/1800,r.ReadByte(),r.ReadByte());
                if(bounds.HasPoint(p))yield return h;
            }
        }
    }
    static IEnumerable<(int x,int y)> Cells(Rect2 r){
        for(int x=Mathf.FloorToInt(r.Position.X*10);x<=r.End.X*10;x++)
        for(int y=Mathf.FloorToInt(-r.End.Y*10);y<=-r.Position.Y*10;y++)yield return (x,y);
    }
    public IEnumerable<(int use,Vector2[] pts)> LandShapes(Rect2 bounds){
        if(polygons.Count==0)yield break;
        using var r=new BinaryReader(File.OpenRead(landFile));
        foreach(var tile in Cells(bounds)){
            if(!polygons.TryGetValue(tile,out var region))continue;
            r.BaseStream.Position=region.offset;
            while(r.BaseStream.Position<region.offset+region.size){
                byte use=r.ReadByte();r.ReadByte();
                int n=r.ReadUInt16();
                var points=new Vector2[n];
                Rect2 box=default;
                for(int i=0;i<n;i++){
                    points[i]=new((tile.x+r.ReadUInt16()/65535f)*.1f,-(tile.y+r.ReadUInt16()/65535f)*.1f);
                    box=i==0?new(points[0],Vector2.Zero):box.Expand(points[i]);
                }
                if(n>=3&&box.Intersects(bounds))yield return (use,points);
            }
        }
    }
    public int Land(Vector2 p){
        double x=(p.X+30d)*360,y=(p.Y+40d)*360;
        if(x<0||x>=95*360||y<0||y>=80*360)return 0;
        int ix=(int)x,iy=(int)y,idx=iy/360*95+ix/360;
        if(!patches.TryGetValue(idx,out var values)){
            if(!File.Exists(cover))return Survey.Sample(p.X,-p.Y).Land;
            using var r=new BinaryReader(File.OpenRead(cover));
            r.BaseStream.Position=4+idx*4;int a=r.ReadInt32(),b=r.ReadInt32();r.BaseStream.Position=a;
            using var stream=new GZipStream(new MemoryStream(r.ReadBytes(b-a)),CompressionMode.Decompress);
            values=new byte[360*360];stream.ReadExactly(values);
            if(patches.Count>48)patches.Clear();
            patches[idx]=values;
        }
        return values[(iy%360)*360+ix%360];
    }
}

public partial class Main
{
    RoadTiles roadTiles,regional;
    Neighbourhood districtData;
    Vector2 historicPoint;
    int historicClass,historicFlags;
    string historicName="";
    bool historicalMark;
    string directoryQuery;
    readonly List<PlaceName> results=new();
    void SearchDirectory(){
        var q=query.Trim();
        if(q!=directoryQuery){
            directoryQuery=q;results.Clear();
            foreach(var p in districtData.All)
                if(q==""||p.Name.Contains(q,StringComparison.OrdinalIgnoreCase))results.Add(p);
        }
        Headers(293,(265,"Mapped place"),(615,"Type"),(795,"Latitude"),(965,"Longitude"),(1155,"Land cover"));
        int off=StartOf(results.Count,modalRow,9);
        for(int i=0;i<9&&i+off<results.Count;i++){
            var p=results[off+i];int y=310+i*48;
            DataRow(i,y,()=>{Close();archiveOn=true;filter.Add("Rail");filter.Add("Road");DescribePoint(p.Point,p.Type is "station" or "halt"?1:-1,0,p.Name);});
            T(265,y+29,p.Name,18,White,bold,0,335);T(615,y+29,p.Type,17,Gold);
            T(795,y+29,(-p.Point.Y).ToString("0.0000")+"°",17,Pale,mono);
            T(965,y+29,p.Point.X.ToString("0.0000")+"°",17,Pale,mono);
            T(1155,y+29,Survey.Classes[Survey.Sample(p.Point.X,-p.Point.Y).Land],17,Pale);
        }
        if(results.Count==0)T(268,345,"No matching historical place. Try a shorter spelling.",18,Dust);
        Pager(253,764,1092,results.Count,9);
    }
    static readonly string[] RoadTypes={"Railway","Yard or local rail","Trunk road","Primary road","Secondary road","Tertiary road","Local road","Street or service road","Track"};
    static readonly int[] MapInk={0xffb544,0xb86a30,0xfff0bc,0xfffffa,0xf2ecda,0xe9e1d7,0xddd1ba,0xd5c8ab,0xb59e72};
    string Provenance(Link l)=>l.Mode is not ("Rail" or "Road")?"New terms apply to the next booking round.":
        l.HistoricalRoute?$"OSM 2020   •   {l.TransferKm:0.0} km terminal access":
        l.TracedRoute?"Rehabilitated 2020 alignment":l.PlayerBuilt||l.Realignments>0||l.Id>=661?"Player alignment":"Scenario alignment   •   See 2020 map";
    void LoadHistory(){
        roadTiles=new RoadTiles(AssetPath("network.bin"));
        regional=new RoadTiles(AssetPath("network_main.bin"));
        districtData=new Neighbourhood(AssetPath("places.tsv"),AssetPath("buildings.bin"),AssetPath("cover.bin"));
        RouteArchive.Load(AssetPath("corridors.bin"));
        GD.Print($"Maps: {roadTiles.Count} detailed tiles, {regional.Count} regional tiles, {districtData.PlaceCount} named places, {districtData.BuildingCount} mapped structures, {RouteArchive.Lines.Count} traced services");
    }
    public override void _ExitTree(){
        roadTiles?.Dispose();regional?.Dispose();
    }
    void ToggleHistory(){
        archiveOn=!archiveOn;
        if(archiveOn){filter.Add("Rail");filter.Add("Road");if(panel is not ("Build" or "Layers"))Panel("");}
        else if(panel=="Archive")Panel("");
        historicalMark=false;
    }
    RoadTiles Source(float z)=>z>=1150||regional.Count==0?roadTiles:regional;
    static bool VisibleType(int grade,float z)=>grade switch{
        0=>true,1=>z>1150,2=>true,3=>z>10,4=>z>72,5=>z>440,6=>z>1100,7=>z>2150,_=>z>2950
    };
    readonly List<Vector2>[] batches=Enumerable.Range(0,9).Select(_=>new List<Vector2>()).ToArray();
    void DrawHistory(Rect2 map){
        foreach(var batch in batches)batch.Clear();
        bool rail=filter.Contains("Rail"),road=filter.Contains("Road");
        float skip=1.7f/zoom;
        var visible=map.Grow(.001f);
        foreach(var way in Source(zoom).In(visible)){
            int grade=way.Grade;
            if(!VisibleType(grade,zoom)||!(grade<2?rail:road)||way.Points.Length<2)continue;
            var list=batches[grade];var a=way.Points[0];
            for(int i=1;i<way.Points.Length;i++){
                var b=way.Points[i];
                if(i+1<way.Points.Length&&a.DistanceSquaredTo(b)<skip*skip)continue;
                if((a.X<visible.Position.X&&b.X<visible.Position.X)||(a.Y<visible.Position.Y&&b.Y<visible.Position.Y)||
                   (a.X>visible.End.X&&b.X>visible.End.X)||(a.Y>visible.End.Y&&b.Y>visible.End.Y)){a=b;continue;}
                if(a!=b){list.Add(a);list.Add(b);}a=b;
            }
        }
        for(int j=8;j>=0;j--){
            if(batches[j].Count<2)continue;
            Color c=ScenicMesh.Tint(MapInk[j]);
            float width=j switch{0=>3.3f,1=>1.5f,2=>2.65f,3=>2.25f,4=>1.8f,5=>1.6f,_=>1.15f};
            if(zoom<100)width*=j<2?.68f:.49f;
            if(zoom>5200)width*=Math.Min(2.15f,zoom/5200);
            var pts=batches[j].ToArray();
            float opacity=archiveOn?1:.62f;
            if(j<4||zoom>6500)baseMap.DrawMultiline(pts,Shade(Dark,.85f*opacity),(width+(j<4?1.65f:.75f))/zoom);
            if(j>=4&&zoom<=6500)c=j==4?C("85663D"):j==5?C("6E563E"):C("435049");
            baseMap.DrawMultiline(pts,Shade(c,opacity),width/zoom);
        }
    }
    void DrawLocalNames(){
        if(zoom<175)return;
        Vector2 corner=Inv(new Vector2(148,147));
        var bounds=new Rect2(corner,Inv(new Vector2(WidthMap-10,804))-corner);
        if(archiveOn&&zoom>1150&&filter.Contains("Rail")){
            foreach(var m in districtData.Markers(bounds)){
                bool signal=m.Type=="signal",cross=m.Type=="level_crossing";
                string kind=signal?"Mapped signal":cross?"Level crossing":m.Type=="halt"?"Halt":"Rail station";
                var point=P(m.Point);float x=point.X,y=point.Y;
                if(signal){
                    Box(x-5,y-17,10,18,Dark,3,White);
                    for(int j=0;j<3;j++)DrawCircle(new(x,y-13+j*5),1.6f,Pale);
                }else if(cross){
                    if(zoom<2250)continue;
                    DrawCircle(point,6,Dark);
                    Line(x-3,y-3,x+3,y+3,White,1.6f);Line(x-3,y+3,x+3,y-3,White,1.6f);
                }else{
                    DrawCircle(point,6,Dark);DrawCircle(point,4,Gold);
                }
                if(panel!="Build")Hit(x-7,y-(signal?17:7),14,signal?21:14,()=>DescribePoint(m.Point,0,0,string.IsNullOrEmpty(m.Name)?kind:m.Name),kind+"   /   "+m.Name+"   •   2020 archive");
            }
        }
        if(!labels)return;
        int count=0;
        foreach(var p in districtData.Places(bounds).Where(q=>q.Type is "city" or "town" or "station"||zoom>1050).OrderBy(q=>q.Type switch{"station"=>0,"city"=>1,"town"=>2,_=>3})){
            if(cities.ContainsKey(p.Name))continue;
            var pos=P(p.Point);
            bool station=p.Type is "station" or "halt";
            if(station&&!filter.Contains("Rail"))continue;
            var w=Math.Min(174,TextWidth(p.Name,15,bold)+15);
            var rect=new Rect2(pos.X+5,pos.Y-23,w,23);
            if(tags.Any(t=>t.Grow(3).Intersects(rect)))continue;
            tags.Add(rect);
            DrawCircle(pos,4,Dark);DrawCircle(pos,2.7f,station?Gold:Pale);
            Box(rect.Position.X,rect.Position.Y,w,23,Shade(Dark,.86f),3);
            T(rect.Position.X+6,rect.Position.Y+17,p.Name,15,station?Gold:White,bold,0,w-10);
            if(panel!="Build")Hit(rect.Position.X,rect.Position.Y,w,23,()=>DescribePoint(p.Point,station?1:-1,0,p.Name),p.Name+"   /   "+p.Type);
            if(++count>=65)break;
        }
        if(historicalMark&&panel=="Archive")DrawArc(P(historicPoint),13,0,Mathf.Tau,30,Gold,3,true);
    }
    void DescribePoint(Vector2 p,int grade,int flags,string name){
        historicPoint=p;historicClass=grade;historicFlags=flags;historicName=name;historicalMark=true;Panel("Archive");
        zoom=Math.Max(zoom,2000);pan=new Vector2(605,447)-p*zoom;
    }
    bool InspectHistoric(Vector2 screen){
        var pos=Inv(screen);
        float close=10/zoom;
        var bounds=new Rect2(pos-Vector2.One*close,Vector2.One*close*2);
        float nearest=close*close;
        int grade=-1,flags=0;
        foreach(var w in Source(zoom).In(bounds)){
            if(!VisibleType(w.Grade,zoom)||!filter.Contains(w.Grade<2?"Rail":"Road"))continue;
            for(int i=1;i<w.Points.Length;i++){
                var q=Geometry2D.GetClosestPointToSegment(pos,w.Points[i-1],w.Points[i]);
                float d=pos.DistanceSquaredTo(q);
                if(d<nearest){nearest=d;grade=w.Grade;flags=w.Flags;historicPoint=q;}
            }
        }
        if(grade>=0)DescribePoint(historicPoint,grade,flags,RoadTypes[grade]);
        else DescribePoint(pos,-1,0,"Site inspection");
        return true;
    }
    void ArchivePane(){
        var p=historicPoint;var q=Survey.Sample(p.X,-p.Y);
        var near=sim.Cities.Where(c=>!c.Overseas).MinBy(c=>L(c).DistanceSquaredTo(p));
        var land=districtData.Land(p);
        StartPane("January 2020   /   OpenStreetMap",historicName);
        Metric(218,"Latitude",(-p.Y).ToString("0.00000")+"°");Metric(251,"Longitude",p.X.ToString("0.00000")+"°");
        Metric(284,"Elevation",N(q.Z)+" m");Metric(317,"Area slope",q.Slope.ToString("0.0")+"%");
        Metric(350,"Land use",Survey.Classes[land]);Metric(383,"Nearby market",near.Name);
        string[] flags={"Bridge","Tunnel","One way","Unpaved"};
        var info=string.Join("  /  ",flags.Where((v,n)=>(historicFlags&(1<<n))!=0));
        T(A,423,info==""?"No extra construction tags":info,17,Gold,bold);
        Para(A,462,396,"The archive records mapped infrastructure. Freight services, gauges and opening dates use separate scenario assumptions.",17,Pale,4);
        Btn(A,574,398,48,"Explore district in 3D",()=>OpenDistrict(p),2);
        Btn(A,634,398,48,"Site a new station",()=>{BeginBuild("Rail");found=true;MapClick(P(p));if(site.HasValue&&historicName!="Site inspection"&&historicClass<2)draftName=historicName+" Junction";},1);
        Btn(A,695,398,48,"View "+near.Name,()=>{archiveOn=false;ShowCity(near);});
        Btn(A,756,398,48,"Return to freight network",ToggleHistory,3);
    }
}
