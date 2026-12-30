using System;
using System.Collections.Generic;
using AfricaSim;
using Godot;

// On demand routing for player-drafted alignments. Main and local OSM tiles
// retain common junction coordinates. Crossing lines alone never imply a turn.
internal sealed class RoutePlanner
{
    const int MaxVertices=160000,MaxArcs=465000,MaxPoints=200;
    const int Start=0,Goal=1;
    const float North=111.195f;
    readonly bool rail;
    readonly Vector2 start,end,scale;
    readonly float distance,reach;
    readonly Dictionary<Vector2,int> ids=new(4096);
    readonly List<Vertex> vertices=new(4096);
    readonly List<Arc> arcs=new(8192);
    bool limited;
    readonly record struct Vertex(Vector2 Point,int First);
    readonly record struct Arc(int To,int Next,float Weight);
    sealed record Alignment(List<Vector2> Points,float Length,float Access);

    public static (List<double[]> Via,string Message) Trace(RoadTiles regional,RoadTiles detailed,City a,City b,string mode)
    {
        if(mode is not ("Road" or "Rail"))return (null,"Select road or rail for a 2020 alignment.");
        static bool Available(City c)=>c!=null&&!c.Overseas&&c.Lon>=-30&&c.Lon<65&&c.Lat>=-40&&c.Lat<40;
        if(!Available(a)||!Available(b))return (null,"Both markets must be in the African map area.");
        if((regional?.Count??0)==0&&(detailed?.Count??0)==0)return (null,"The 2020 transport archive is unavailable.");
        var planner=new RoutePlanner(a,b,mode=="Rail");
        return planner.Find(regional,detailed);
    }

    RoutePlanner(City a,City b,bool rail)
    {
        this.rail=rail;
        start=new((float)a.Lon,-(float)a.Lat);
        end=new((float)b.Lon,-(float)b.Lat);
        // Local equirectangular metric, in km. The campaign calculates the
        // final geodesic quote from the selected polyline.
        scale=new(North*MathF.Cos((start.Y+end.Y)*MathF.PI/360),North);
        distance=Km(start,end);
        reach=Math.Min(rail?14f:4f,.185f*distance);
        vertices.Add(new(start,-1));
        vertices.Add(new(end,-1));
    }

    (List<double[]>,string) Find(RoadTiles regional,RoadTiles detailed)
    {
        if(distance<.5f)return (null,"Choose two markets at least 500 m apart.");
        const string split="Trace this alignment in shorter sections.";
        if(distance>4800)return (null,split);
        // Search limits are based on tiles, vertices and arcs. Disk contention
        // and the OS scheduler must not determine which roads are available.
        bool major=(regional?.Count??0)>0;
        Alignment best=null;
        if(major){
            ReadRegional(regional);
            best=Search();
        }
        // Main-network junctions survive regional simplification. At local
        // scales, add street access or freight sidings from the full archive.
        // Keep the regional answer if a dense neighbourhood exceeds the budget.
        if(!limited && (detailed?.Count??0)>0 && !ReferenceEquals(regional,detailed)
            && (best==null||distance<55||best.Access>(rail?4.5f:1.25f))){
            int count=arcs.Count;
            ReadLocal(detailed,major);
            if(arcs.Count!=count){
                var detailedRoute=Search();
                if(detailedRoute!=null)best=detailedRoute;
            }
        }
        if(best==null){
            if(limited)return (null,split);
            return (null,rail?"No connected 2020 railway found. Set waypoints.":"No connected 2020 road found. Set waypoints.");
        }
        var via=Simplify(best.Points);
        string access=best.Access>.049f?$"  •  {best.Access:0.0} km of access links":"";
        return (via,$"2020 {(rail?"rail":"road")}  •  {best.Length:N1} km{access}");
    }

    float Km(Vector2 a,Vector2 b)=>((a-b)*scale).Length();
    static float Fraction(Vector2 relative,Vector2 edge)
    {
        float squared=edge.LengthSquared();
        return squared>0?Math.Clamp(relative.Dot(edge)/squared,0,1):0;
    }
    float Offset(Vector2 p)
    {
        Vector2 edge=(end-start)*scale,q=(p-start)*scale;
        return (q-edge*Fraction(q,edge)).Length();
    }
    static (int x,int y) Tile(Vector2 p)=>((int)MathF.Floor(p.X*4),(int)MathF.Floor(-p.Y*4));
    static Vector2 Center(int x,int y)=>new((x+.5f)*.25f,-(y+.5f)*.25f);
    void ReadRegional(RoadTiles source)
    {
        float width=Math.Clamp(distance*.32f,19,180);
        int pad=(int)Math.Ceiling(width*4/scale.X);
        var a=Tile(start);var b=Tile(end);
        for(int y=Math.Min(a.y,b.y)-pad;y<=Math.Max(a.y,b.y)+pad;y++)
        for(int x=Math.Min(a.x,b.x)-pad;x<=Math.Max(a.x,b.x)+pad;x++){
            if(Offset(Center(x,y))>width+20)continue;
            ReadWays(source.Read(x,y),false);
            if(limited)return;
        }
    }
    void ReadLocal(RoadTiles source,bool major)
    {
        // Visit the market tiles first, then adjoining tiles. This avoids
        // decoding every residential road in the bounding box of a long trip.
        var queue=new PriorityQueue<(int x,int y),float>();
        var seen=new HashSet<(int x,int y)>();
        void Near(Vector2 p){
            var t=Tile(p);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                int x=t.x+i,y=t.y+j;
                if(!seen.Add((x,y)))continue;
                var c=Center(x,y);
                float dx=Math.Max(0,Math.Abs(c.X-start.X)-.125f)*scale.X;
                float dy=Math.Max(0,Math.Abs(c.Y-start.Y)-.125f)*scale.Y;
                float ex=Math.Max(0,Math.Abs(c.X-end.X)-.125f)*scale.X;
                float ey=Math.Max(0,Math.Abs(c.Y-end.Y)-.125f)*scale.Y;
                float endpoint=MathF.Sqrt(Math.Min(dx*dx+dy*dy,ex*ex+ey*ey));
                if(endpoint<=reach+3||distance<75&&Offset(c)<=30||!major&&distance<180&&Offset(c)<=22)
                    queue.Enqueue((x,y),endpoint);
            }
        }
        Near(start);Near(end);
        if(distance<75||!major&&distance<180){
            for(float km=10;km<distance;km+=10)Near(start.Lerp(end,km/distance));
        }
        int budget=major?8:16;
        while(queue.TryDequeue(out var t,out _)&&budget-- > 0){
            ReadWays(source.Read(t.x,t.y),true);
            if(limited)return;
        }
    }
    void ReadWays(List<HistoricWay> ways,bool local)
    {
        if(ways==null)return;
        foreach(var way in ways){
            int g=way.Grade;
            // Grade 1 contains both light transit and yards. Bit 5 singles
            // out freight-capable rail sidings, spurs and crossovers.
            if(rail?g!=0&&(g!=1||(way.Flags&32)==0):g<2||g>8)continue;
            if(way.Points.Length<2)continue;
            if(local&&g>=5){
                var p=way.Points[0];
                float near=Math.Min(Km(p,start),Km(p,end));
                // Keep residential streets near the terminals. They are too
                // dense to use across an intercity truck corridor.
                if(g>=7 && near>1.05f && (distance>18||Offset(p)>.49f))continue;
                if(g==6 && near>3.6f && (distance>=55||Offset(p)>2.8f))continue;
                if(g==5 && near>8 && (distance>=75||Offset(p)>9))continue;
            }
            float factor=g switch {1=>1.65f,3=>1.035f,4=>1.09f,5=>1.18f,6=>1.27f,7=>1.65f,8=>2.8f,_=>1};
            if(!rail&&(way.Flags&8)!=0)factor*=1.38f;
            bool both=(way.Flags&4)==0;
            int from=VertexId(way.Points[0]);
            for(int i=1;i<way.Points.Length;i++){
                int to=VertexId(way.Points[i]);
                if(from!=to)Segment(from,to,factor,both);
                from=to;
                if(vertices.Count>=MaxVertices||arcs.Count>=MaxArcs){limited=true;return;}
            }
        }
    }
    int VertexId(Vector2 point)
    {
        if(ids.TryGetValue(point,out int id))return id;
        id=Node(point);
        ids.Add(point,id);
        return id;
    }
    int Node(Vector2 point)
    {
        int id=vertices.Count;
        vertices.Add(new(point,-1));
        // The only off-network links lead from/to the two chosen markets.
        // A heavy access penalty favours a close station over a shortcut.
        float a=Km(start,point),b=Km(end,point);
        if(a<=reach)Connect(Start,id,a*7);
        if(b<=reach)Connect(id,Goal,b*7);
        return id;
    }
    void Connect(int from,int to,float cost)
    {
        int index=arcs.Count;
        var v=vertices[from];
        arcs.Add(new(to,v.First,cost));
        vertices[from]=new(v.Point,index);
    }
    void Segment(int from,int to,float factor,bool both)
    {
        Vector2 a=vertices[from].Point,b=vertices[to].Point,edge=(b-a)*scale;
        float length=edge.Length();
        if(length<.00001f)return;
        // Project each market onto long edges. The resulting private vertices
        // are never shared between crossing roads, bridges or different tracks.
        float Projection(Vector2 p){
            Vector2 r=(p-a)*scale;
            float t=Fraction(r,edge);
            if(t*length<.002f||(1-t)*length<.002f||(r-edge*t).LengthSquared()>reach*reach)return 1;
            return t;
        }
        float first=Projection(start),last=Projection(end);
        if(first>last)(first,last)=(last,first);
        void Link(int u,int v,float d){
            Connect(u,v,d*factor);
            if(both)Connect(v,u,d*factor);
        }
        float previous=0;
        if(first<1){
            int point=Node(a.Lerp(b,first));
            Link(from,point,first*length);from=point;previous=first;
        }
        if(last<1&&last>previous){
            int point=Node(a.Lerp(b,last));
            Link(from,point,(last-previous)*length);from=point;previous=last;
        }
        Link(from,to,(1-previous)*length);
    }
    Alignment Search()
    {
        if(vertices[Start].First<0)return null;
        int n=vertices.Count;
        var parent=new int[n];
        var cost=new float[n];
        Array.Fill(cost,float.PositiveInfinity);
        cost[Start]=0;
        var open=new PriorityQueue<int,float>();
        open.Enqueue(Start,distance);
        while(open.TryDequeue(out int id,out float priority)){
            if(id==Goal){
                var points=new List<Vector2>();
                int current=parent[Goal];
                while(current!=Start){
                    points.Add(vertices[current].Point);
                    current=parent[current];
                }
                if(points.Count<2)return null;
                points.Reverse();
                float access=Km(start,points[0])+Km(points[^1],end);
                float km=access;
                for(int i=1;i<points.Count;i++)km+=Km(points[i-1],points[i]);
                if(km>distance*2.25f+8||access>distance*.32f)return null;
                return new(points,km,access);
            }
            if(priority>cost[id]+Km(vertices[id].Point,end)+.001f)continue;
            for(int j=vertices[id].First;j>=0;j=arcs[j].Next){
                var e=arcs[j];
                float score=cost[id]+e.Weight;
                if(score>=cost[e.To])continue;
                parent[e.To]=id;cost[e.To]=score;
                open.Enqueue(e.To,score+Km(vertices[e.To].Point,end));
            }
        }
        return null;
    }

    // Best-first Douglas–Peucker keeps the largest bends, plus the beginning
    // and end of any access links, even when the map drawing cap is reached.
    List<double[]> Simplify(List<Vector2> points)
    {
        var keep=new bool[points.Count];
        var work=new PriorityQueue<(int a,int i,int b),float>();
        float tolerance=Math.Clamp(distance/4200,.008f,.19f);
        void Split(int a,int b){
            Vector2 anchor=points[a],edge=(points[b]-anchor)*scale;
            float best=tolerance*tolerance;int far=-1;
            for(int i=a+1;i<b;i++){
                Vector2 r=(points[i]-anchor)*scale;
                float error=(r-edge*Fraction(r,edge)).LengthSquared();
                if(error>best){best=error;far=i;}
            }
            if(far>=0)work.Enqueue((a,far,b),-best);
        }
        keep[0]=keep[^1]=true;
        Split(0,keep.Length-1);
        int count=2;
        while(count<MaxPoints&&work.TryDequeue(out var w,out _)){
            keep[w.i]=true;count++;
            Split(w.a,w.i);Split(w.i,w.b);
        }
        var via=new List<double[]>(count);
        for(int i=0;i<keep.Length;i++){
            if(!keep[i]||Km(start,points[i])<.001f||Km(end,points[i])<.001f)continue;
            via.Add(new double[]{points[i].X,-points[i].Y});
        }
        // An exactly straight alignment still has a selectable point on the line.
        if(via.Count==0){
            var p=points.Count>2?points[points.Count/2]:(points[0]+points[1])*.5f;
            via.Add(new double[]{p.X,-p.Y});
        }
        return via;
    }
}
