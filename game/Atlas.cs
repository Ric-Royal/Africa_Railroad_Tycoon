using Godot;
using AfricaSim;
using System;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    sealed class Shape{
        public string Name;
        public Vector2[] Points;
        public Rect2 Bounds;
        public Shape(string name,Vector2[] p){
            Name=name; Points=p; Bounds=new Rect2(p[0],Vector2.Zero);
            foreach(var v in p)Bounds=Bounds.Expand(v);
        }
        public bool Contains(Vector2 p)=>Bounds.HasPoint(p)&&Geometry2D.IsPointInPolygon(p,Points);
    }
    sealed class Route{
        public Vector2[] Points;
        public bool HasTransfers;
        public List<double[]> Source;
        public float[] Dist;
        public Rect2 Bounds;
        public Vector2 At(double t,out float angle){
            float n=(float)Math.Clamp(t,0,1)*Dist[^1];
            int hit=Array.BinarySearch(Dist,n);
            int i=Math.Clamp(hit<0?~hit:hit,1,Dist.Length-1);
            if(t>=1)i=Dist.Length-1;
            var v=Points[i]-Points[i-1];angle=v.Angle();
            return Points[i-1].Lerp(Points[i],Math.Clamp((n-Dist[i-1])/Math.Max(Dist[i]-Dist[i-1],.00001f),0,1));
        }
    }
    readonly List<Shape> shapes=new();
    readonly List<Route> paths=new();
    readonly List<City> visibleCities=new();
    readonly List<(Vector2,Shipment)> moving=new();
    readonly Dictionary<string,Vector2> countries=new();
    readonly HashSet<string> filter=new();
    readonly List<Rect2> tags=new();
    bool ownedOnly;
    float zoom=10;
    Vector2 pan=new(620,445);
    string style="Network";
    City buildA,buildB;
    string buildMode="Rail";
    bool found;
    Vector2? site;
    string region="";
    readonly List<double[]> via=new();
    readonly List<Vector2> draft=new();
    static Vector2 L(City c)=>new((float)c.Lon,(float)-c.Lat);
    Vector2 P(Vector2 p)=>pan+p*zoom;
    Vector2 Inv(Vector2 p)=>(p-pan)/zoom;
    float WidthMap=>panel==""?W:X;
    bool IsMap(Vector2 pos)=>pos.X>0&&pos.X<WidthMap&&pos.Y>78&&pos.Y<836;
    void LoadGeography(){
        InitSurveys();
        if(Godot.FileAccess.FileExists("res://data/terrain.bin")){
            var grid=Godot.FileAccess.GetFileAsBytes("res://data/terrain.bin");
            if(grid.Length==1141*961*3)Survey.Terrain=grid;
        }
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        var opts=new JsonSerializerOptions{IncludeFields=true,PropertyNameCaseInsensitive=true};
        starts=JsonSerializer.Deserialize<List<City>>(root.GetProperty("cities"),opts).Where(c=>!c.Overseas).OrderBy(c=>c.Country).ThenBy(c=>c.Name).ToList();
        var largest=new Dictionary<string,double>();
        foreach(var geo in root.GetProperty("shapes").EnumerateArray()){
            string name=geo.GetProperty("country").GetString();
            var pts=geo.GetProperty("points").EnumerateArray().Select(pair=>new Vector2(pair[0].GetSingle(),-pair[1].GetSingle())).ToArray();
            if(pts.Length<3)continue;
            var s=new Shape(name,pts[0]==pts[^1]?pts:pts.Append(pts[0]).ToArray());shapes.Add(s);
            if(name.StartsWith("World")||name=="Lake")continue;
            var area=s.Bounds.Area;
            if(!largest.TryGetValue(name,out var old)||area>old){largest[name]=area;countries[name]=s.Bounds.GetCenter();}
        }
        shapes.Sort((a,b)=>a.Bounds.Area.CompareTo(b.Bounds.Area));
    }
    void PrepareRoutes(){
        paths.Clear();
        foreach(Link l in sim.Links){
            var ps=new List<Vector2>{L(cities[l.A])};
            foreach(var pt in l.Via)ps.Add(new((float)pt[0],(float)-pt[1]));
            ps.Add(L(cities[l.B]));
            if(l.Mode=="Air"&&ps.Count==2){
                Vector2 a=ps[0],b=ps[1];float h=Math.Min(13,a.DistanceTo(b)*.17f);
                for(int n=1;n<26;n++){float t=n/26f;ps.Insert(n,a.Lerp(b,t)-new Vector2(0,4*h*t*(1-t)));}
            }
            // Market centres usually lie outside the actual rail or road terminal.
            // Keep their access legs in the quote, but stop trains at the railhead.
            bool access=l.HistoricalRoute&&l.Via.Count>=2;
            var bounds=new Rect2(ps[0],Vector2.Zero).Expand(ps[^1]);
            if(access){ps.RemoveAt(ps.Count-1);ps.RemoveAt(0);}
            Route r=new(){HasTransfers=access,Source=l.Via,Points=ps.ToArray(),Dist=new float[ps.Count],Bounds=bounds.Expand(ps[0])};
            for(int i=1;i<ps.Count;i++){r.Dist[i]=r.Dist[i-1]+ps[i-1].DistanceTo(ps[i]);r.Bounds=r.Bounds.Expand(ps[i]);}
            paths.Add(r);
        }
    }
    void PanTo(City c,float z){zoom=z;pan=new Vector2(WidthMap*.54f,442)-L(c)*zoom;ClampPan();}
    void CenterHome(){city=cities[sim.Home];link=null;Panel("Home");PanTo(city,28);}
    void Continent(){zoom=9.4f;pan=new Vector2(WidthMap*.54f,455)-new Vector2(16,-1)*zoom;ClampPan();}
    void Globe(){zoom=5.2f;pan=new Vector2(WidthMap*.53f,515)-new Vector2(16,0)*zoom;ClampPan();}
    void ClampPan(){pan.X=Math.Clamp(pan.X,WidthMap*.5f-164*zoom,WidthMap*.5f+128*zoom);pan.Y=Math.Clamp(pan.Y,420-66*zoom,420+70*zoom);}
    void Zoom(float factor,Vector2 center){var p=Inv(center);zoom=Math.Clamp(zoom*factor,4.3f,35000);pan=center-p*zoom;ClampPan();}
    void ShowCity(City c,bool center=true){
        city=c;link=null;Panel("City");if(center)PanTo(c,Math.Max(zoom,28));
    }
    void ShowLink(Link route,bool center=true){
        archiveOn=false;
        link=route;city=cities[route.A];Panel("Service");
        if(center){
            Rect2 b=paths[route.Id].Bounds;
            zoom=Math.Clamp(Math.Min(755/(.5f+b.Size.X),509/(.5f+b.Size.Y)),4.3f,78);
            pan=new Vector2(618,455)-b.GetCenter()*zoom;ClampPan();
        }
    }
    bool Shown(Link r)=>!archiveOn&&(r==link||(!ownedOnly||r.Owned)&&filter.Contains(r.Mode));
    void ResetFilters(){filter.Clear();foreach(string s in modes)filter.Add(s);ownedOnly=false;style="Network";}
    // Keep the geographic network in a separate canvas. Freight positions,
    // tooltips and menus change at frame rate, while the track geometry rarely does.
    SubViewport mapLayer;
    Node2D baseMap;
    int layerId;
    void RefreshMapLayer(){
        HashCode key=new();
        key.Add(sim);key.Add(link);key.Add(pan);key.Add(zoom);key.Add(WidthMap);
        key.Add(style);key.Add(satelliteOn);key.Add(ownedOnly);
        key.Add(groundView);key.Add(archiveOn);key.Add(panel=="Build");
        foreach(var mode in modes)key.Add(filter.Contains(mode));
        if(style=="Risks")foreach(var n in sim.Incidents)key.Add(n.Country);
        foreach(var l in sim.Links){
            key.Add(l.Owned);key.Add(l.ReadyDays>0||!l.Active);
            if(style=="Volume")key.Add((float)l.Load);
            if(style=="Risks")key.Add(l.Delay>0);
        }
        int id=key.ToHashCode();
        if(mapLayer==null){
            mapLayer=new SubViewport{Size=new Vector2I(W,H),Disable3D=true,HandleInputLocally=false};
            AddChild(mapLayer);
            baseMap=new Node2D();
            mapLayer.AddChild(baseMap);
            baseMap.Draw+=DrawGeography;
        }else if(layerId==id)return;
        layerId=id;
        baseMap.QueueRedraw();
        mapLayer.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        QueueRedraw();
    }
    void DrawGeography(){
        if(page!="play"||sim==null)return;
        baseMap.DrawRect(new Rect2(0,0,W,H),Dark);
        var screen=new Rect2(0,62,WidthMap,785);
        var map=new Rect2(Inv(screen.Position),screen.Size/zoom);
        baseMap.DrawSetTransform(pan,0,Vector2.One*zoom);
        baseMap.DrawTextureRect(satelliteOn?satellite:earth,new(-180,-90,360,180),false,satelliteOn?Colors.White:new Color(.79f,.86f,.81f));
        if(!satelliteOn&&groundView>0&&Survey.Ground!=null)baseMap.DrawTextureRect(Thematic(groundView),new(-30,-40,95,80),false);
        foreach(Shape s in shapes){
            if(!map.Intersects(s.Bounds)||s.Bounds.Size.Length()*zoom<3)continue;
            bool risk=style=="Risks"&&sim.Incidents.Any(n=>n.Country==s.Name);
            baseMap.DrawPolyline(s.Points,risk?Red:Shade(satelliteOn?White:Dark,s.Name=="Lake"?.31f:.42f), (risk?3:1.1f)/zoom,true);
        }
        if(archiveOn||zoom>450||panel=="Build"&&zoom>100)DrawHistory(map);
        for(int k=0;k<3;k++)foreach(Link l in sim.Links){
            if(k!=(l==link?2:l.Owned?1:0)||!Shown(l))continue;
            Route shape=paths[l.Id];if(!map.Intersects(shape.Bounds.Grow(.1f)))continue;
            bool main=k>0;
            var tone=style switch{"Volume"=>l.Load>.65?Red:l.Load>.23?Gold:Mint,"Risks"=>l.Delay>0||!l.Active?Red:White,_=>Tone(l.Mode)};
            if(l.ReadyDays>0||!l.Active)tone=Dust;
            float thickness=(k==2?5.4f:main?4.3f:l.Mode=="Rail"?2.7f:l.Mode=="Road"?1.6f:2.1f);
            if(zoom<12&&!main)thickness*=.75f;
            if(style=="Volume")thickness+=3*(float)l.Load;
            if(shape.HasTransfers){
                DrawAccess(L(cities[l.A]),shape.Points[0],main);
                DrawAccess(L(cities[l.B]),shape.Points[^1],main);
            }
            if(main||l.Mode=="Rail"||zoom>14)baseMap.DrawPolyline(shape.Points,Shade(Dark,main?.97f:.52f),(thickness+(main?4:1.9f))/zoom,true);
            baseMap.DrawPolyline(shape.Points,Shade(tone,main?1:zoom>20?.94f:.76f),thickness/zoom,true);
            if(l.Mode=="Rail"&&zoom>22){
                int count=Math.Min(135,(int)(shape.Dist[^1]*zoom/14));
                for(int j=0;j<count;j++){
                    var a=shape.At((j+.5)/(count+.01),out var ang);
                    var v=Vector2.Down.Rotated(ang)*(main?5:3)/zoom;
                    baseMap.DrawLine(a-v,a+v,Shade(Dark,.62f),1.4f/zoom);
                }
            }
        }
    }
    void DrawAccess(Vector2 market,Vector2 terminal,bool main){
        if(market.DistanceTo(terminal)*zoom<2)return;
        baseMap.DrawDashedLine(market,terminal,Shade(Dark,.79f),(main?4:3)/zoom,5/zoom);
        baseMap.DrawDashedLine(market,terminal,Shade(White,.96f),(main?2:1.3f)/zoom,5/zoom);
        baseMap.DrawCircle(terminal,3/zoom,Dark);
        baseMap.DrawCircle(terminal,1.7f/zoom,White);
    }
    void MapDraw(){
        if(mapLayer==null)return;
        DrawTexture(mapLayer.GetTexture(),Vector2.Zero);
        var screen=new Rect2(0,62,WidthMap,785);
        if(labels)foreach(var kv in countries){
            var p=P(kv.Value);
            if(!screen.HasPoint(p)||zoom<8||(zoom<14&&kv.Key.Length>12))continue;
            var text=kv.Key.ToUpperInvariant();
            if(zoom>16||StartsBig(kv.Key))T(p.X,p.Y,text,zoom>23?20:16,Shade(satelliteOn?White:Dark,.75f),mono,1);
        }
        moving.Clear();
        if(showTraffic)foreach(var s in sim.Shipments){
            Link l=sim.Links[s.LinkId];
            if(!Shown(l)||(!l.Owned&&l!=link&&zoom<12&&s.Id%5!=0))continue;
            double f=l.Mode=="Rail"?sim.TrainState(s.Id,frac)?.Progress??s.Progress:Math.Clamp(s.Progress+frac/Math.Max(1,s.Days),0,1);
            bool forward=l.A==s.From;
            var pos=P(paths[l.Id].At(forward?f:1-f,out float angle));
            if(!screen.HasPoint(pos))continue;
            if(!l.Owned&&link!=l&&moving.Count>190)continue;
            float size=l.Owned||l==link?1.06f:zoom>19?.78f:.52f;
            if(l.Mode=="Pipe"){DrawCircle(pos,3,Mint);continue;}
            DrawSetTransform(pos,angle+(forward?0:Mathf.Pi),Vector2.One*size);
            Vehicle(l.Mode,l.Owned);
            moving.Add((pos,s));
        }
        DrawSetTransform(Vector2.Zero);
        tags.Clear();visibleCities.Clear();
        foreach(var c in sim.Cities){
            var p=P(L(c));if(!screen.HasPoint(p))continue;visibleCities.Add(c);
            DrawCircle(p,c.Port?6:4,Dark);DrawCircle(p,c.Port?3.8f:2.4f,c.Station?Gold:c.Port?Sky:White);
        }
        foreach(var c in visibleCities.OrderByDescending(a=>a==city||a==buildA||a==buildB||a.Name==link?.B?10:a.Station?5:a.Port?2:1).ThenByDescending(a=>a.Population)){
            var pos=P(L(c));bool selected=c==city||c==buildA||c==buildB||c.Name==link?.B;
            if(selected||c.Station)DrawArc(pos,10,0,Mathf.Tau,24,selected?Gold:Mint,3,true);
            if(!labels&&!selected||zoom<12&&!selected&&!c.Created&&!c.Station&&c.Population<1200000&&!c.Overseas)continue;
            int z=selected?18:zoom<17?14:16;
            float w=TextWidth(c.Name,z,bold)+16,h=z+9;
            var rect=new Rect2(pos.X+11,pos.Y-h-1,w,h);
            if(rect.End.X>WidthMap-10)rect.Position-=new Vector2(22+w,0);
            if(!selected&&tags.Any(t=>rect.Grow(5).Intersects(t)))continue;
            tags.Add(rect);Box(rect.Position.X,rect.Position.Y,w,h,selected?Gold:Shade(Dark,c.Station?.97f:.8f),4);
            T(rect.Position.X+8,rect.End.Y-6,c.Name,z,selected?Dark:c.Station?Mint:White,bold);
            if(panel!="Build"||buildB==null)Hit(rect.Position.X,rect.Position.Y,w,h,()=>CityClick(c),c.Country+" • "+N(c.Population)+" people");
        }
        if(archiveOn||zoom>450)DrawLocalNames();
        DrawSurvey();
        SignalMap();
        GroundLegend();
        if(IsMap(pointer)&&modal==""&&pointer.X>120&&!dragging&&!targets.Any(t=>t.Box.HasPoint(pointer))){
            var c=NearestCity(pointer);var s=NearestCargo(pointer);var l=s==null?NearestLink(pointer):sim.Links[s.LinkId];
            if(c!=null)hint=c.Name+" • "+c.Country+"  /  "+string.Join(", ",c.Goods);
            else if(s!=null)hint=$"{s.Good}   •   {N(s.Tonnes)} t   /   {s.From} → {s.To}";
            else if(l!=null)hint=l.Mode+"   /   "+Names(l)+"   /   "+N(l.Km)+" km";
        }
        if(satelliteOn)Box(WidthMap-604,805,598,26,Shade(Dark,.9f),5);
        Cap(WidthMap-14,825,(satelliteOn?"NASA Blue Marble, July 2004  •  ":"")+"© OpenStreetMap contributors  •  Natural Earth",satelliteOn||groundView>0?White:Dark,13,2);
    }
    bool StartsBig(string name)=>name is "South Africa" or "Egypt" or "Algeria" or "Niger" or "Chad" or "Sudan" or "Ethiopia" or "Mali" or "Angola" or "Libya";
    void Vehicle(string mode,bool own){
        Color body=own?Gold:Tone(mode);
        if(mode=="Air"){
            DrawColoredPolygon(new Vector2[]{new(19,0),new(3,-4),new(-5,-18),new(-9,-18),new(-5,-3),new(-13,-3),new(-16,-8),new(-19,-8),new(-16,0),new(-19,8),new(-16,8),new(-13,3),new(-5,3),new(-9,18),new(-5,18),new(3,4)},Dark);
            Fill(-14,-2,26,4,body);return;
        }
        if(mode=="Sea"){
            DrawColoredPolygon(new Vector2[]{new(-14,-7),new(8,-7),new(19,0),new(8,7),new(-14,7)},Dark);
            Fill(-11,-5,5,10,White);Fill(-3,-4,11,8,body);return;
        }
        Fill(-12,-7,27,14,Dark);Fill(-10,-5,16,10,body);Fill(8,-4,5,8,White);
        if(mode=="Rail"){Fill(-30,-6,17,12,Dark);Fill(-28,-4,13,8,own?Mint:White);Fill(-47,-6,16,12,Dark);Fill(-45,-4,12,8,Red);}
    }
    City NearestCity(Vector2 pos)=>visibleCities.Where(c=>P(L(c)).DistanceSquaredTo(pos)<185).MinBy(c=>P(L(c)).DistanceSquaredTo(pos));
    Shipment NearestCargo(Vector2 pos)=>moving.Where(m=>m.Item1.DistanceSquaredTo(pos)<180).OrderBy(m=>m.Item1.DistanceSquaredTo(pos)).Select(m=>m.Item2).FirstOrDefault();
    Link NearestLink(Vector2 pos){
        var p=Inv(pos);float best=9/zoom; Link near=null;
        foreach(var l in sim.Links){
            var r=paths[l.Id];
            if(!Shown(l)||!r.Bounds.Grow(best).HasPoint(p))continue;
            for(int i=1;i<r.Points.Length;i++){
                float d=p.DistanceTo(Geometry2D.GetClosestPointToSegment(p,r.Points[i-1],r.Points[i]));
                if(d<best){best=d;near=l;}
            }
        }
        return near;
    }
    void MapClick(Vector2 pos){
        City c=NearestCity(pos);
        if(c!=null){CityClick(c);return;}
        if(panel=="Build"){
            Vector2 v=Inv(pos);
            if(found){ChooseSite(v);return;}
            if(buildA!=null&&buildB==null&&via.Count<25){
                if(buildMode=="Sea"&&!seaPlanner.IsWater(v.X,-v.Y)){Toast("Pick a waypoint in open water.");return;}
                via.Add(new[]{(double)v.X,(double)-v.Y});return;}
            Toast("Choose a named terminal on the map.");return;
        }
        if(archiveOn&&InspectHistoric(pos))return;
        var s=NearestCargo(pos);
        if(s!=null){Track(s);return;}
        var l=NearestLink(pos);
        if(l!=null){ShowLink(l,false);return;}
        Panel("");link=null;city=null;
    }
    void CityClick(City c){
        if(panel=="Build"&&!found){
            if(buildMode=="Sea"&&!c.Port){Toast("This market needs a seaport. Choose a port or use New port.");return;}
            if(buildMode=="Air"&&!c.Airport){Toast("This market needs an airport.");return;}
            if(c.Overseas&&buildMode is not ("Sea" or "Air")){Toast("Use Sea or Air for overseas services.");return;}
            if(buildA==null||buildB!=null){ResetAlignment();ClearCourse(false);buildA=c;buildB=null;via.Clear();}
            else if(c!=buildA){buildB=c;if(buildMode=="Sea")ChartCourse();}
            else Toast("Choose a different destination.");
        }else if(panel=="Build"&&portSite){
            if(c.Port)OpenPort(c);
            else {ShowCity(c,false);detail=2;Toast("Choose Build next to Port, or select open ground for a new port.");}
        }else ShowCity(c,false);
    }
    void ResetDraft(){ResetAlignment();editingTrack=null;ClearCourse(false);buildA=buildB=null;via.Clear();site=null;portSite=found=false;draftName=coastHint="";}
    void BeginBuild(string mode,City from=null){
        Panel("Build");ResetDraft();archiveOn=false;link=null;buildMode=mode;buildA=from;filter.Add(mode);
        if(WidthMap<pan.X-zoom*164)ClampPan();
    }
    void DrawSurvey(){
        if(panel!="Build")return;
        if(DrawShapeSurvey())return;
        if(found&&site.HasValue){
            Vector2 pos=P(site.Value);
            DrawCircle(pos,14,Dark);DrawCircle(pos,11,Gold);DrawCircle(pos,5,Dark);
            if(portSite){DrawArc(pos,20,0,Mathf.Tau,40,White,2,true);DrawArc(pos,23,0,Mathf.Tau,40,Dark,2,true);}
        }
        if(found||buildA==null)return;
        draft.Clear();draft.Add(L(buildA));draft.AddRange(via.Select(v=>new Vector2((float)v[0],(float)-v[1])));
        if(buildB!=null)draft.Add(L(buildB));else if(IsMap(pointer))draft.Add(Inv(pointer));
        for(int i=1;i<draft.Count;i++){
            var a=P(draft[i-1]);var b=P(draft[i]);
            DrawLine(a,b,Dark,6,true);
            if(buildMode=="Sea"&&buildB!=null&&courseFailure=="")DrawLine(a,b,Sky,3,true);
            else if(currentPlan==null){DrawDashedLine(a,b,Gold,3,9);DrawCircle(a,6,Gold);}
            else DrawLine(a,b,currentPlan.Reuse?Gold:Mint,3,true);
        }
    }
    bool NearCoast(City c)=>c.Port||seaPlanner.NearCoast(c.Lon,c.Lat,45);
    string CrossCheck(){
        if(buildA==null||buildB==null||buildMode=="Air")return "";
        if(buildMode=="Sea")return courseFailure!=""?courseFailure:seaPlanner.Validate(buildA,buildB,via);
        var pts=new List<Vector2>{L(buildA)};
        pts.AddRange(via.Select(v=>new Vector2((float)v[0],(float)-v[1])));pts.Add(L(buildB));
        float error=0;
        for(int k=1;k<pts.Count;k++){
            float dist=pts[k].DistanceTo(pts[k-1]);int count=Math.Clamp((int)Math.Ceiling(dist/.23f),1,450);
            for(int i=0;i<count;i++){
                var p=pts[k-1].Lerp(pts[k],(i+.5f)/count);
                bool onLand=shapes.Any(s=>s.Name!="Lake"&&s.Contains(p));
                if(!onLand)error+=dist/count;else error=0;
                if(error>.6f)return "Open water crossing. Reroute or use a port.";
            }
        }
        return "";
    }
}
