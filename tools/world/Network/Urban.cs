using System.Text.Json;
using System.Buffers.Binary;

// Fixed 0.1° atlas cells. Store the small indices separately so local 3D
// scenes need only seek to the few neighbourhoods visible from the camera.
sealed class SpatialFile
{
    sealed class Tile
    {
        readonly List<byte[]> pages=new();
        int used;
        public int Size;
        public void Write(ReadOnlySpan<byte> bytes)
        {
            Size=checked(Size+bytes.Length);
            while(!bytes.IsEmpty){
                if(pages.Count==0||used==pages[^1].Length){
                    int n=pages.Count==0?128:Math.Min(16384,pages[^1].Length*2);
                    pages.Add(GC.AllocateUninitializedArray<byte>(n));used=0;
                }
                int take=Math.Min(bytes.Length,pages[^1].Length-used);
                bytes[..take].CopyTo(pages[^1].AsSpan(used));
                used+=take;bytes=bytes[take..];
            }
        }
        public void Save(FileStream file)
        {
            int remaining=Size;
            foreach(var page in pages){
                int n=Math.Min(remaining,page.Length);
                file.Write(page,0,n);remaining-=n;
            }
            if(remaining!=0)throw new InvalidDataException("Tile size mismatch");
        }
    }
    readonly Dictionary<(int x,int y),Tile> tiles=new();
    public void Add(int x,int y,ReadOnlySpan<byte> value)
    {
        if(!tiles.TryGetValue((x,y),out var tile))tiles[(x,y)]=tile=new Tile();
        tile.Write(value);
    }
    public void Save(string path)
    {
        using var data=File.Create(path+".bin");
        using var index=new BinaryWriter(File.Create(path+".idx"));
        foreach(var (key,tile) in tiles.OrderBy(t=>t.Key.y).ThenBy(t=>t.Key.x)){
            index.Write((short)key.x);index.Write((short)key.y);
            index.Write(checked((int)data.Position));index.Write(tile.Size);
            tile.Save(data);
        }
        Console.WriteLine($"{path} {tiles.Count:N0} tiles {data.Length:N0} bytes");
        tiles.Clear();
    }
}

sealed class Urban
{
    const int Unit=1000000; // tenths of a degree in 1e-7-degree units
    static int Tile(int p)=>p>=0?p/Unit:(p+1)/Unit-1;
    readonly SpatialFile buildings=new(),districts=new();
    readonly HashSet<(int,int)> neighbourhoods=new();
    public int Count;
    public Urban(string world)
    {
        using var data=JsonDocument.Parse(File.ReadAllText(world));
        foreach(var c in data.RootElement.GetProperty("cities").EnumerateArray()){
            if(c.GetProperty("country").GetString()!.StartsWith("World"))continue;
            int x=(int)Math.Floor(c.GetProperty("lon").GetDouble()*10);
            int y=(int)Math.Floor(c.GetProperty("lat").GetDouble()*10);
            // One ring of 0.1-degree cells around the market's own tile.
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)neighbourhoods.Add((x+dx,y+dy));
        }
    }
    public void Save(string directory)
    {
        buildings.Save(Path.Combine(directory,"buildings"));
        districts.Save(Path.Combine(directory,"urban"));
    }
    static byte Category(string v)=>v switch{
        "residential" or "house" or "apartments" or "terrace" or "detached" or "bungalow" or "hut" or "semidetached_house" or "dormitory"=>1,
        "industrial" or "factory" or "warehouse" or "hangar" or "manufacture" or "barn" or "farm_auxiliary"=>2,
        "retail" or "office" or "hotel" or "commercial" or "shop" or "supermarket"=>3,
        "government" or "public" or "hospital" or "school" or "civic" or "train_station" or "church" or "mosque" or "cathedral" or "college" or "university"=>4,
        _=>0
    };
    public void Record(ReadOnlySpan<int> ids,Nodes nodes,string type,string levels)
    {
        var origin=nodes[ids[0]];
        double scale=Math.Cos(origin.Lat*Math.PI/180),best=0,c=0,s=0;
        var prev=nodes[ids[^1]];
        foreach(int id in ids){
            var p=nodes[id];double x=(p.X-prev.X)*scale,y=p.Y-prev.Y;
            double len=x*x+y*y;
            if(len>best){best=len;c=x;s=y;}
            prev=p;
        }
        if(best<=0)return;
        double magnitude=Math.Sqrt(best);
        c/=magnitude;s/=magnitude;
        double u0=0,u1=0,v0=0,v1=0;
        foreach(int id in ids){
            var p=nodes[id];double x=(p.X-origin.X)*scale,y=p.Y-origin.Y;
            double u=x*c+y*s,v=-x*s+y*c;
            u0=Math.Min(u0,u);u1=Math.Max(u1,u);v0=Math.Min(v0,v);v1=Math.Max(v1,v);
        }
        double uMid=(u0+u1)/2,vMid=(v0+v1)/2;
        int cx=origin.X+(int)Math.Round((uMid*c-vMid*s)/scale),cy=origin.Y+(int)Math.Round(uMid*s+vMid*c);
        double l=(u1-u0)*.11132,w=(v1-v0)*.11132;
        double bearing=Math.Atan2(c,s)*1800/Math.PI;
        if(l<w){(l,w)=(w,l);bearing+=900;}
        if(w<12||l>10000)return;
        byte.TryParse(levels,out byte floors);
        Span<byte> bytes=stackalloc byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(bytes,cx);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..],cy);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[8..],(ushort)Math.Round(l));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[10..],(ushort)Math.Round(w));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[12..],(ushort)(((int)Math.Round(bearing)+1800)%1800));
        bytes[14]=floors;bytes[15]=Category(type);
        buildings.Add(Tile(cx),Tile(cy),bytes);Count++;
    }
    public static int Land(string k,string v)=>(k,v) switch{
        ("natural","water") or ("waterway","riverbank" or "dock") or ("landuse","reservoir" or "basin")=>1,
        ("leisure","park" or "garden" or "pitch" or "golf_course") or
        ("landuse","grass" or "meadow" or "recreation_ground" or "village_green") or ("natural","grassland")=>2,
        ("natural","wood" or "scrub") or ("landuse","forest")=>3,
        ("landuse","farmland" or "orchard" or "plant_nursery" or "vineyard" or "allotments" or "farm")=>4,
        ("landuse","residential")=>5,
        ("landuse","industrial" or "quarry" or "port")=>6,
        ("landuse","commercial" or "retail")=>7,
        ("landuse","railway")=>8,
        ("aeroway","aerodrome" or "apron" or "runway" or "taxiway")=>9,
        _=>0
    };
    record struct XY(double X,double Y);
    readonly List<XY> original=new(),ring=new(),buffer=new();
    byte[] packed=new byte[16384];
    static void Clip(List<XY> source,List<XY> result,bool vertical,bool lower,int edge)
    {
        result.Clear();
        if(source.Count==0)return;
        var a=source[^1];double va=(vertical?a.X:a.Y)-edge;
        foreach(var b in source){
            double vb=(vertical?b.X:b.Y)-edge;
            if(va*vb<0){
                double t=va/(va-vb);
                result.Add(vertical?new XY(edge,a.Y+t*(b.Y-a.Y)):new XY(a.X+t*(b.X-a.X),edge));
            }
            if(lower?vb>=0:vb<=0)result.Add(b);
            a=b;va=vb;
        }
    }
    public void Polygon(ReadOnlySpan<int> ids,Nodes nodes,int kind)
    {
        original.Clear();
        var p=nodes[ids[0]];
        int minx=p.X,miny=p.Y,maxx=p.X,maxy=p.Y;
        foreach(int id in ids){
            p=nodes[id];original.Add(new(p.X,p.Y));
            minx=Math.Min(minx,p.X);maxx=Math.Max(maxx,p.X);
            miny=Math.Min(miny,p.Y);maxy=Math.Max(maxy,p.Y);
        }
        int xmax=Tile(maxx),ymax=Tile(maxy);
        for(int x=Tile(minx);x<=xmax;x++)for(int y=Tile(miny);y<=ymax;y++){
            if(!neighbourhoods.Contains((x,y)))continue;
            Clip(original,buffer,true,true,x*Unit);
            Clip(buffer,ring,true,false,(x+1)*Unit);
            Clip(ring,buffer,false,true,y*Unit);
            Clip(buffer,ring,false,false,(y+1)*Unit);
            if(ring.Count<3)continue;
            if(packed.Length<(ring.Count+1)*4)Array.Resize(ref packed,(ring.Count+1)*4);
            int n=0;uint last=0,first=0;long area2=0;
            foreach(var v in ring){
                uint u0=(uint)Math.Round((v.X-x*Unit)*65535/Unit),v0=(uint)Math.Round((v.Y-y*Unit)*65535/Unit);
                uint pos=u0|(v0<<16);
                if(n==0)first=pos;
                else if(last==pos)continue;
                else area2+=(long)(last&65535)*v0-(long)(last>>16)*u0;
                last=pos;
                BinaryPrimitives.WriteUInt32LittleEndian(packed.AsSpan(4*n+4),pos);
                n++;
            }
            if(first==last)n--;
            area2+=(long)(last&65535)*(first>>16)-(long)(last>>16)*(first&65535);
            if(n<3||Math.Abs(area2)<64)continue;
            packed[0]=(byte)kind;packed[1]=0;
            BinaryPrimitives.WriteUInt16LittleEndian(packed.AsSpan(2),checked((ushort)n));
            districts.Add(x,y,packed.AsSpan(0,4*n+4));
        }
    }
}
