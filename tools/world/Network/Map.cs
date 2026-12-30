using System.Text;
using System.Diagnostics;

sealed class Map : IDisposable
{
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly Nodes nodes=new();
    readonly List<string> strings=new();
    readonly Atlas atlas=new();
    readonly Urban buildings;
    readonly StreamWriter places,signals;
    readonly long[] counts=new long[9];
    long ways,missing,localities,latestNode,latestWay;
    public Map(string world,string directory)
    {
        Directory.CreateDirectory(directory);
        buildings=new Urban(world);
        places=new StreamWriter(Path.Combine(directory,"places.tsv"),false,new UTF8Encoding(false)){NewLine="\n"};
        signals=new StreamWriter(Path.Combine(directory,"signals.tsv"),false,new UTF8Encoding(false)){NewLine="\n"};
    }
    public void Dispose(){places.Dispose();signals.Dispose();}
    public void Status()=>Console.WriteLine($"{watch.Elapsed:hh\\:mm\\:ss} nodes {nodes.Count:N0}, ways {ways:N0}, buildings {buildings.Count:N0}, places {localities:N0}, missing {missing:N0}, RAM {Environment.WorkingSet>>20} MB");
    public void Save(string directory)
    {
        Dispose();
        buildings.Save(directory);
        Console.WriteLine("Counts: "+string.Join(", ",counts));
        File.WriteAllText(Path.Combine(directory,"source.json"),System.Text.Json.JsonSerializer.Serialize(new {
            nodes=nodes.Count,ways,missing,counts,latestNode,latestWay
        }));
        atlas.Save(directory,nodes);
        Status();
    }
    public void Block(ReadOnlySpan<byte> bytes)
    {
        Proto b=new(bytes);
        while(b.More){
            int k=b.Field();
            switch(k){
                case 10:
                    strings.Clear();
                    var text=new Proto(b.Bytes());
                    while(text.More){
                        if(text.Field()!=10)throw new InvalidDataException("Bad string table");
                        strings.Add(Encoding.UTF8.GetString(text.Bytes()));
                    }
                    break;
                case 18:Group(b.Bytes());break;
                case 136:if(b.Var()!=100)throw new InvalidDataException("Unexpected granularity"); break;
                case 144:if(b.Var()!=1000)throw new InvalidDataException("Unexpected timestamp unit"); break;
                case 152:case 160:if(b.Var()!=0)throw new InvalidDataException("Unexpected offset");break;
                default:b.Skip(k);break;
            }
        }
    }
    void Group(ReadOnlySpan<byte> bytes)
    {
        Proto p=new(bytes);
        while(p.More){
            int k=p.Field();
            switch(k){
                case 10:throw new InvalidDataException("Expected DenseNodes");
                case 18:Dense(p.Bytes());break;
                case 26:Way(p.Bytes()); break;
                default:p.Skip(k);break;
            }
        }
    }
    void Dense(ReadOnlySpan<byte> bytes)
    {
        Proto p=new(bytes),ids=default,ys=default,xs=default,tags=default;
        while(p.More){
            int k=p.Field();
            switch(k){
                case 10:ids=new(p.Bytes());break;
                case 42:NodeInfo(p.Bytes());break;
                case 66:ys=new(p.Bytes());break;
                case 74:xs=new(p.Bytes());break;
                case 82:tags=new(p.Bytes());break;
                default:p.Skip(k);break;
            }
        }
        long id=0;int lat=0,lon=0;
        while(ids.More){
            id+=ids.Delta();lat+=(int)ys.Delta();lon+=(int)xs.Delta();
            Point pt=new(lon,lat);
            nodes.Add(id,pt);
            if(tags.More){
                int k=(int)tags.Var();
                if(k!=0)NodeTags(k,ref tags,pt);
            }
        }
        if(tags.More||xs.More||ys.More)throw new InvalidDataException("Dense array lengths differ");
    }
    void NodeInfo(ReadOnlySpan<byte> bytes)
    {
        Proto p=new(bytes);
        while(p.More){
            int k=p.Field();
            if(k==18){
                long t=0;
                Proto deltas=new(p.Bytes());
                while(deltas.More){t+=deltas.Delta();latestNode=Math.Max(latestNode,t);}
            }
            else p.Skip(k);
        }
    }
    void WayInfo(ReadOnlySpan<byte> bytes)
    {
        Proto p=new(bytes);
        while(p.More){
            int k=p.Field();
            if(k==16){latestWay=Math.Max(latestWay,(long)p.Var());return;}
            p.Skip(k);
        }
    }
    void NodeTags(int k,ref Proto tags,Point pt)
    {
        string name="",eng="",type="",station="",marker="";
        do{
            string v=strings[(int)tags.Var()];
            switch(strings[k]){
                case "name":name=v;break;
                case "name:en":eng=v;break;
                case "place":if(v is "city" or "town" or "village" or "hamlet" or "suburb")type=v;break;
                case "railway":
                    if(v is "station" or "halt")station=v;
                    if(v is "station" or "halt" or "signal" or "level_crossing")marker=v;
                    break;
            }
        }while((k=(int)tags.Var())!=0);
        if(type!=""||station!="")Place(eng!=""?eng:name,pt,station!=""?station:type);
        if(marker!="")signals.WriteLine($"{pt.Lon:F7}\t{pt.Lat:F7}\t{marker}\t{Clean(eng!=""?eng:name)}");
    }
    static string Clean(string value)=>value.Replace('\t',' ').Replace('\n',' ').Replace('\r',' ').Trim();
    void Place(string name,Point pt,string type){
        if(string.IsNullOrWhiteSpace(name))return;
        name=Clean(name);
        places.WriteLine($"{name}\t{pt.Lon:F7}\t{pt.Lat:F7}\t{type}");
        localities++;
    }
    static int Road(string v)=>v switch{
        "motorway" or "trunk" or "motorway_link" or "trunk_link"=>2,
        "primary" or "primary_link"=>3,
        "secondary" or "secondary_link"=>4,
        "tertiary" or "tertiary_link"=>5,
        "unclassified" or "road"=>6,
        "residential" or "living_street" or "service"=>7,
        "track"=>8,_=>-1
    };
    int[] indices=new int[4096];
    void Way(ReadOnlySpan<byte> bytes)
    {
        ways++;
        Proto w=new(bytes),keys=default,vals=default,refs=default;
        while(w.More){
            int k=w.Field();
            switch(k){
                case 18:keys=new(w.Bytes());break;
                case 26:vals=new(w.Bytes()); break;
                case 34:WayInfo(w.Bytes());break;
                case 66:refs=new(w.Bytes());break;
                default:w.Skip(k);break;
            }
        }
        int road=-1,rail=-1,flags=0,land=0;
        string building="",levels="",name="",eng="",station="";
        bool service=false,area=false,reverse=false;
        while(keys.More){
            var key=strings[(int)keys.Var()];var v=strings[(int)vals.Var()];
            switch(key){
                case "highway":road=Road(v);break;
                case "railway":
                    rail=v switch{"rail" or "narrow_gauge"=>0,"tram" or "light_rail" or "subway" or "funicular" or "monorail"=>1,_=>-1};
                    if(v=="narrow_gauge")flags|=16;
                    if(v is "station" or "halt")station=v;
                    break;
                case "gauge":if(int.TryParse(v,out int gauge)&&gauge>0&&gauge<1435)flags|=16;break;
                case "service":service=v is "yard" or "siding" or "spur" or "crossover";break;
                case "area":area=v=="yes";break;
                case "bridge":if(v!="no")flags|=1;break;
                case "tunnel":if(v!="no")flags|=2;break;
                case "oneway":
                    if(v is "yes" or "1" or "true" or "-1")flags|=4;
                    reverse=v=="-1";break;
                case "surface":
                    if(v is "unpaved" or "gravel" or "earth" or "fine_gravel" or "mud" or "dirt" or "sand" or "compacted" or "ground" or "grass" or "laterite" or "clay" or "pebblestone")flags|=8;
                    break;
                case "building":if(v!="no")building=v;break;
                case "building:levels":levels=v;break;
                case "name":name=v;break;
                case "name:en":eng=v;break;
                case "natural":case "landuse":case "waterway":case "leisure":case "aeroway":
                    int mapped=Urban.Land(key,v);
                    if(mapped>0&&(land==0||mapped==1))land=mapped;
                    break;
            }
        }
        int type=rail>=0?(service?1:rail):area?-1:road;
        if(rail==0&&service)flags|=32;
        if(type<0&&building==""&&station==""&&land==0)return;
        long id=0;int n=0;
        while(refs.More){
            id+=refs.Delta();
            int index=nodes.Index(id);
            if(index<0){missing++;return;}
            if(n==indices.Length)Array.Resize(ref indices,n*2);
            indices[n++]=index;
        }
        if(n<2)return;
        var path=indices.AsSpan(0,n);
        if(station!=""){
            long x=0,y=0;
            int count=path[0]==path[^1]?n-1:n;
            for(int i=0;i<count;i++){Point p=nodes[path[i]];x+=p.X;y+=p.Y;}
            Place(eng!=""?eng:name,new Point((int)(x/count),(int)(y/count)),station);
        }
        if(building!=""&&n>=4&&path[0]==path[^1])buildings.Record(path[..^1],nodes,building,levels);
        if(land!=0&&n>=4&&path[0]==path[^1])buildings.Polygon(path[..^1],nodes,land);
        if(type<0)return;
        if(reverse)path.Reverse();
        counts[type]++;
        atlas.Add(path,nodes,type,flags);
    }
}
