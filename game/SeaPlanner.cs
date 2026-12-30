using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AfricaSim;

// Deterministic ocean routing for the strategic map. The coastline uses the
// same political polygons as the atlas, including the overseas gateways.
// The only permitted inland sections are terminal approaches and the
// existing Port Said–Suez canal. This is a game model, not a nautical chart.
internal sealed class SeaPlanner
{
    const int W=10240,H=4608,Scale=40,Root=64;
    const double West=-112,South=-50,Rad=Math.PI/180;
    const string Offshore="Select an offshore waypoint in open water.";
    readonly record struct P(double X,double Y){
        public bool Finite => double.IsFinite(X) && double.IsFinite(Y);
        public double[] Coords()=>new[]{X,Y};
    }
    readonly record struct Box(int X,int Y,int Side){
        public P Center=>Position(X+Side*.5,Y+Side*.5);
    }
    readonly record struct Edge(int To,double Cost,bool Canal=false);
    readonly record struct Harbor(P Center,List<P> Approach);
    readonly Dictionary<string,Harbor> harbors=new();
    readonly List<int> tree=new(W/Root*H/Root);
    readonly List<Box> areas=new();
    readonly List<Edge>[] edges;
    readonly bool[] ocean;
    readonly List<P> canal=new();
    readonly double[] distance;
    readonly int[] back;
    readonly bool[] viaCanal;
    readonly PriorityQueue<int,double> queue=new();
    int north=-1,south=-1;
    static double U(P p)=>(p.X-West)*Scale;
    static double V(P p)=>(p.Y-South)*Scale;
    static P Position(double x,double y)=>new(West+x/Scale,South+y/Scale);
    static P Read(JsonElement p)=>new(p[0].GetDouble(),p[1].GetDouble());
    static P Site(City c)=>new(c.Lon,c.Lat);
    static double Km(P a,P b){
        double x=Math.Sin((a.X-b.X)*Rad*.5),y=Math.Sin((a.Y-b.Y)*Rad*.5);
        return 12742*Math.Asin(Math.Sqrt(Math.Clamp(x*x*Math.Cos(a.Y*Rad)*Math.Cos(b.Y*Rad)+y*y,0,1)));
    }
    public SeaPlanner(string worldJson){
        using var world=JsonDocument.Parse(worldJson);
        var data=world.RootElement;
        BuildMesh(data.GetProperty("shapes"));
        edges=new List<Edge>[areas.Count];
        for(int i=0;i<edges.Length;i++)edges[i]=new(4);
        ocean=new bool[areas.Count];
        distance=new double[areas.Count];
        back=new int[areas.Count];
        viaCanal=new bool[areas.Count];
        ConnectWater();
        var links=data.GetProperty("links");
        foreach(var entry in links.EnumerateArray()){
            if(entry.GetProperty("mode").GetString()!="Sea")continue;
            if(entry.GetProperty("a").GetString()=="Port Said" && entry.GetProperty("b").GetString()=="Suez"){
                var channel=entry.GetProperty("via").EnumerateArray().Select(Read).ToArray();
                if(channel.Length>1)ConnectCanal(channel);
                break;
            }
        }
        // River ports can lie far inland. Only use an extended approach
        // if the original campaign contains that specific port and path.
        foreach(var item in data.GetProperty("cities").EnumerateArray()){
            if(!item.TryGetProperty("port",out var port)||!port.GetBoolean())continue;
            string name=item.GetProperty("name").GetString();
            P p=new(item.GetProperty("lon").GetDouble(),item.GetProperty("lat").GetDouble());
            if(Nearest(p,45)!=null)continue;
            List<P> best=null;double nearest=double.MaxValue;
            foreach(var link in links.EnumerateArray()){
                if(link.GetProperty("mode").GetString()!="Sea")continue;
                bool reverse=link.GetProperty("b").GetString()==name;
                if(!reverse && link.GetProperty("a").GetString()!=name)continue;
                if(!link.TryGetProperty("via",out var v))continue;
                var points=v.EnumerateArray().Select(Read).ToList();
                if(reverse)points.Reverse();
                P last=p;double len=0;var leg=new List<P>();
                foreach(var q in points){
                    len+=Km(last,q);
                    if(len>210)break;
                    leg.Add(q);last=q;
                    var exit=Nearest(q,9);
                    if(exit==null)continue;
                    len+=Km(q,exit.Value);
                    if(len<nearest){
                        Add(leg,exit.Value);
                        best=leg;nearest=len;
                    }
                    break;
                }
            }
            if(best!=null)harbors[name]=new(p,best);
        }
    }

    // Horizontal scan conversion of the atlas polygons. Cells touched by
    // an edge are blocked too, to avoid sailing across thin headlands.
    void BuildMesh(JsonElement shapes){
        var mask=new byte[W*H];
        var hits=new List<double>();
        foreach(var shape in shapes.EnumerateArray()){
            var polygon=shape.GetProperty("points").EnumerateArray().Select(Read)
                .Select(p=>new P(U(p),V(p))).ToArray();
            if(polygon.Length<3)continue;
            int low=Math.Max(0,(int)Math.Floor(polygon.Min(q=>q.Y)));
            int high=Math.Min(H-1,(int)Math.Ceiling(polygon.Max(q=>q.Y)));
            if(high<low)continue;
            for(int y=low;y<=high;y++){
                hits.Clear();
                var a=polygon[^1];
                foreach(var b in polygon){
                    if((a.Y>y+.5)!=(b.Y>y+.5))
                        hits.Add(a.X+(y+.5-a.Y)*(b.X-a.X)/(b.Y-a.Y));
                    a=b;
                }
                hits.Sort();
                for(int n=1;n<hits.Count;n+=2){
                    int from=Math.Max(0,(int)Math.Floor(hits[n-1])),to=Math.Min(W-1,(int)Math.Floor(hits[n]));
                    if(from<=to)mask.AsSpan(y*W+from,to-from+1).Fill(1);
                }
            }
            P prev=polygon[^1];
            foreach(var next in polygon){
                double dx=next.X-prev.X,dy=next.Y-prev.Y;
                int steps=1+(int)(Math.Max(Math.Abs(dx),Math.Abs(dy))*3);
                for(int j=0;j<steps;j++){
                    int x=(int)Math.Floor(prev.X+dx*j/steps),y=(int)Math.Floor(prev.Y+dy*j/steps);
                    if((uint)x<W && (uint)y<H)mask[y*W+x]=1;
                }
                prev=next;
            }
        }
        // Open sea is represented by large squares. Only mixed coastal
        // squares split down to 1/40-degree resolution. Drop the raster
        // once the index is built to keep idle memory usage low.
        for(int i=0;i<(W/Root)*(H/Root);i++)tree.Add(0);
        int index=0;
        for(int y=0;y<H;y+=Root)for(int x=0;x<W;x+=Root)Split(mask,index++,x,y,Root);
    }
    void Split(byte[] mask,int index,int x,int y,int size){
        byte land=mask[y*W+x];
        if(size>1)for(int j=0;j<size;j++){
            if(mask.AsSpan((y+j)*W+x,size).IndexOfAnyExcept(land)<0)continue;
            int child=tree.Count,half=size/2;
            tree[index]=-child;
            for(int i=0;i<4;i++)tree.Add(0);
            for(int i=0;i<4;i++)Split(mask,child+i,x+(i&1)*half,y+(i>>1)*half,half);
            return;
        }
        if(land!=0)return;
        areas.Add(new(x,y,size));
        tree[index]=areas.Count;
    }
    int Cell(int x,int y){
        if((uint)x>=W || (uint)y>=H)return -1;
        int id=tree[(y/Root)*(W/Root)+x/Root];
        for(int bit=Root/2;id<0;bit>>=1)
            id=tree[-id+((x&bit)!=0?1:0)+((y&bit)!=0?2:0)];
        return id-1;
    }
    int Cell(P p)=>Cell((int)Math.Floor(U(p)),(int)Math.Floor(V(p)));
    bool Open(int index)=>index>=0&&ocean[index];
    public bool IsWater(double lon,double lat)=>Open(Cell(new P(lon,lat)));
    void Join(int i,int j,double cost,bool canalLeg=false){
        edges[i].Add(new(j,cost,canalLeg)); edges[j].Add(new(i,cost,canalLeg));
    }
    void ConnectWater(){
        for(int i=0;i<areas.Count;i++){
            var b=areas[i];
            int size=b.Side,x=b.X+size/2,y=b.Y+size/2;
            Neighbour(Cell(b.X-1,y));Neighbour(Cell(b.X+size,y));
            Neighbour(Cell(x,b.Y-1));Neighbour(Cell(x,b.Y+size));
            void Neighbour(int j){
                if(j<0||areas[j].Side<size || areas[j].Side==size&&j<i)return;
                Join(i,j,Km(b.Center,areas[j].Center));
            }
        }
        int seed=Cell(new P(0,-20));
        if(seed<0)throw new InvalidOperationException("No Atlantic Ocean in the map.");
        var open=new Queue<int>();open.Enqueue(seed);ocean[seed]=true;
        while(open.TryDequeue(out int i)){
            foreach(var e in edges[i])if(!ocean[e.To]){ocean[e.To]=true;open.Enqueue(e.To);}
        }
    }
    void ConnectCanal(P[] channel){
        P? start=Nearest(channel[0],30),end=Nearest(channel[^1],30);
        if(!start.HasValue||!end.HasValue)return;
        north=Cell(start.Value);south=Cell(end.Value);
        Add(canal,start.Value);
        foreach(var p in channel)Add(canal,p);
        Add(canal,end.Value);
        double km=Km(areas[north].Center,canal[0])+Km(areas[south].Center,canal[^1]);
        for(int k=1;k<canal.Count;k++)km+=Km(canal[k-1],canal[k]);
        Join(north,south,km,true);
    }
    P? Nearest(P p,double radiusKm){
        if(!p.Finite || Math.Abs(p.Y)>63 || !double.IsFinite(radiusKm) || radiusKm<0 || radiusKm>250)return null;
        if(Open(Cell(p)))return p;
        int x=(int)Math.Floor(U(p)),y=(int)Math.Floor(V(p));
        int dy=(int)Math.Ceiling(radiusKm*Scale/111)+1,dx=(int)Math.Ceiling(dy/Math.Cos(p.Y*Rad))+1;
        P? found=null;
        for(int v=y-dy;v<=y+dy;v++)for(int u=x-dx;u<=x+dx;u++){
            if(!Open(Cell(u,v)))continue;
            var q=Position(u+.5,v+.5);
            double km=Km(p,q);
            if(km>radiusKm)continue;
            radiusKm=km;found=q;
        }
        return found;
    }
    public bool NearCoast(double lon,double lat,double radiusKm=45){
        if(!double.IsFinite(lon+lat+radiusKm)||radiusKm<0||radiusKm>250||lon< -30||lon>65||lat< -40||lat>40)return false;
        P p=new(lon,lat);
        if(!Open(Cell(p)))return Nearest(p,radiusKm).HasValue;
        // The regional terrain grid and the atlas shore can disagree by a
        // few km. A near-coast market is acceptable, but the open sea is not.
        // The placement UI additionally requires actual land and a country.
        double tolerance=Math.Min(5,radiusKm);
        int x=(int)Math.Floor(U(p)),y=(int)Math.Floor(V(p));
        for(int j=y-4;j<=y+4;j++)for(int i=x-4;i<=x+4;i++)
            if(Cell(i,j)<0 && Km(p,Position(i+.5,j+.5))<=tolerance)return true;
        return false;
    }
    static void Add(List<P> result,P q){
        if(result.Count==0||result[^1]!=q)result.Add(q);
    }
    bool Approach(City c,out List<P> leg){
        P p=Site(c);
        if(harbors.TryGetValue(c.Name,out var harbor)&&Km(p,harbor.Center)<.01){leg=harbor.Approach;return true;}
        var q=Nearest(p,45);leg=new();
        if(!q.HasValue)return false;
        leg.Add(q.Value);return true;
    }

    // Walk every intersected fine cell (voxel traversal). The two side
    // neighbours at a diagonal corner matter too: no corner-cutting.
    bool Clear(P a,P b){
        double x=U(a),y=V(a),dx=U(b)-x,dy=V(b)-y;
        int col=(int)Math.Floor(x),row=(int)Math.Floor(y);
        int endX=(int)Math.Floor(U(b)),endY=(int)Math.Floor(V(b));
        if(!Open(Cell(col,row))||!Open(Cell(endX,endY)))return false;
        int sx=Math.Sign(dx),sy=Math.Sign(dy);
        double tx=sx==0?double.PositiveInfinity:((sx>0?col+1:col)-x)/dx;
        double ty=sy==0?double.PositiveInfinity:((sy>0?row+1:row)-y)/dy;
        double incX=sx==0?0:1/Math.Abs(dx),incY=sy==0?0:1/Math.Abs(dy);
        while(col!=endX||row!=endY){
            if(row==endY||col!=endX&&tx<ty-1e-10){col+=sx;tx+=incX;}
            else if(col==endX||ty<tx-1e-10){row+=sy;ty+=incY;}
            else{
                if(!Open(Cell(col+sx,row))||!Open(Cell(col,row+sy)))return false;
                col+=sx;row+=sy;tx+=incX;ty+=incY;
            }
            if(!Open(Cell(col,row)))return false;
        }
        return true;
    }
    bool Simplify(List<P> raw,List<P> result){
        // Shortcut a run of connected water tiles only after a clear
        // line-of-sight check. Explicit user waypoints terminate a run.
        int i=0;
        while(i<raw.Count-1){
            int hi=raw.Count-1,lo=i+1;
            if(!Clear(raw[i],raw[lo]))return false;
            if(Clear(raw[i],raw[hi]))lo=hi;
            else while(lo<hi-1){
                int j=(hi+lo)/2;
                if(Clear(raw[i],raw[j]))lo=j;else hi=j;
            }
            Add(result,raw[lo]);i=lo;
        }
        return true;
    }
    bool Leg(List<P> result,P target,ref bool usedCanal){
        var from=result[^1];
        if(Clear(from,target)){Add(result,target);return true;}
        int first=Cell(from),last=Cell(target);
        if(!Open(first)||!Open(last))return false;
        Array.Fill(distance,double.PositiveInfinity);
        queue.Clear();queue.Enqueue(first,0);
        distance[first]=0;back[first]=-1;viaCanal[first]=false;
        var goal=areas[last].Center;
        while(queue.TryDequeue(out int u,out double score)){
            if(u==last)break;
            if(score>distance[u]+Km(areas[u].Center,goal)+1e-6)continue;
            foreach(var e in edges[u]){
                double alt=distance[u]+e.Cost;
                if(alt>=distance[e.To])continue;
                distance[e.To]=alt;back[e.To]=u;viaCanal[e.To]=e.Canal;
                queue.Enqueue(e.To,alt+Km(areas[e.To].Center,goal));
            }
        }
        if(!double.IsFinite(distance[last]))return false;
        var path=new List<int>();
        for(int i=last;i>=0;i=back[i])path.Add(i);
        path.Reverse();
        var raw=new List<P>{from};
        foreach(var i in path){
            if(viaCanal[i]){
                bool forward=i==south;
                Add(raw,forward?canal[0]:canal[^1]);
                if(!Simplify(raw,result))return false;
                for(int j=1;j<canal.Count;j++)Add(result,forward?canal[j]:canal[^(j+1)]);
                usedCanal=true;raw.Clear();raw.Add(result[^1]);
            }
            Add(raw,areas[i].Center);
        }
        Add(raw,target);
        return Simplify(raw,result);
    }
    public (List<double[]> Via,string Message) Plan(City a,City b,List<double[]> waypoints=null){
        if(a==null||b==null||!a.Port||!b.Port)return (null,"Both ends need a working seaport.");
        if(a==b||Site(a)==Site(b))return (null,"Choose two different seaports.");
        if(!Approach(a,out var start))return (null,$"No ocean access at {a.Name}.");
        if(!Approach(b,out var finish))return (null,$"No ocean access at {b.Name}.");
        const string blocked="No navigable sea lane found. Try another waypoint.";
        if(waypoints?.Count>64)return (null,"Plan up to 64 intermediate sea waypoints.");
        bool usedCanal=false;
        var track=new List<P>{Site(a)};
        foreach(var p in start)Add(track,p);
        if(waypoints!=null)foreach(var p in waypoints){
            if(p==null||p.Length!=2||!IsWater(p[0],p[1]))return (null,Offshore);
            if(!Leg(track,new(p[0],p[1]),ref usedCanal))return (null,blocked);
        }
        if(!Leg(track,finish[^1],ref usedCanal))return (null,blocked);
        for(int i=finish.Count-2;i>=0;i--)Add(track,finish[i]);
        Add(track,Site(b));
        var via=track.Skip(1).SkipLast(1).Select(p=>p.Coords()).ToList();
        string check=Validate(a,b,via);
        if(check!="")return (null,check);
        string lane=usedCanal?"Via Suez Canal":"Open-water course";
        return (via,$"{lane}  •  {via.Count} {(via.Count==1?"point":"points")}");
    }
    static bool Match(List<P> path,int index,int step,List<P> known){
        foreach(var p in known){
            if(index<0||index>=path.Count||path[index]!=p)return false;
            index+=step;
        }
        return true;
    }
    public string Validate(City a,City b,List<double[]> via){
        if(a==null||b==null||!a.Port||!b.Port)return "Both ends need a working seaport.";
        if(a==b||Site(a)==Site(b))return "Choose two different seaports.";
        if(!Approach(a,out var first)||!Approach(b,out var last))return "A terminal has no ocean access.";
        var path=new List<P>{Site(a)};
        if(via!=null)foreach(var p in via){
            if(p==null||p.Length!=2||!double.IsFinite(p[0])||!double.IsFinite(p[1]))return Offshore;
            Add(path,new(p[0],p[1]));
        }
        Add(path,Site(b));
        int left=0,right=path.Count-1;
        if(!Open(Cell(path[left]))){
            if(!Match(path,1,1,first))return "Route from the origin's harbour entrance.";
            left=first.Count;
        }
        if(!Open(Cell(path[right]))){
            if(!Match(path,right-1,-1,last))return "Route to the destination's harbour entrance.";
            right-=last.Count;
        }
        if(left>right||!Open(Cell(path[left]))||!Open(Cell(path[right])))return "No open-water section.";
        for(int k=left;k<right;){
            if(canal.Count>1 && (k+canal.Count-1)<=right &&
                (Match(path,k,1,canal)||Match(path,k+canal.Count-1,-1,canal))){
                k+=canal.Count-1;continue;
            }
            if(!Clear(path[k],path[k+1]))return "Course crosses land. Add a waypoint at sea.";
            k++;
        }
        return "";
    }
}
