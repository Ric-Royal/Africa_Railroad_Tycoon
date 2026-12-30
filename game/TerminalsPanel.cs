using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using AfricaSim;

public partial class Main
{
    SeaPlanner seaPlanner;
    bool portSite;
    string connectMode="Sea";
    bool nearOnly;
    string coastHint="";
    string courseInfo="",courseFailure="";
    List<double[]> seaControls;
    static readonly string[] SiteTypes={"Station","Port","Airport","Warehouse","Factory"};
    static readonly string[] SiteBenefits={
        "Rail capacity and handling","Sea capacity and handling","Cargo flights and handling",
        "Storage, capacity and shelf life","Processing and local jobs"
    };
    void Facilities(City c){
        for(int i=0;i<SiteTypes.Length;i++){
            int y=326+68*i;
            var type=SiteTypes[i];
            int level=c.FacilityLevel(type);
            var p=sim.Projects.FirstOrDefault(p=>p.City==c.Name&&p.Type==type);
            int stationWorks=type=="Station"&&p==null?sim.StationDays(c):0;
            bool blocked=type=="Port"&&level==0&&!NearCoast(c);
            string action=level>0?"Upgrade":"Build";
            Quote q=sim.Facility(c.Name,type);
            var ownedText=level>0?"  ·  L"+level:"";
            T(A,y+23,(type=="Station"?"Rail station":type)+ownedText,18,White,bold,0,186);
            T(A,y+49,p!=null?$"Work in progress    /    Opens at level {p.TargetLevel}":stationWorks>0?"Included in railway construction":SiteBenefits[i],15,p!=null||stationWorks>0?Gold:Dust,null,0,395);
            bool available=!c.Overseas&&!blocked&&p==null&&stationWorks==0&&level<City.MaxFacilityLevel&&!sim.Ended;
            string text=c.Overseas?"Overseas":stationWorks>0?stationWorks+" days left":p!=null?p.Days+" days left":level>=City.MaxFacilityLevel?"Fully upgraded":blocked?"Coast required":action+"  "+Money(q.Cost);
            Btn(1368,y,206,34,text,available?()=>Order(action+" "+type.ToLowerInvariant()+"  ·  "+c.Name,
                yes=>sim.Facility(c.Name,type,yes)):null,q.Ok?(level>0?2:5):0,
                (q.Ok?q.Days+" days  ·  ":"")+q.Message,16);
            Line(A,y+59,R,y+59,Edge);
        }
        if(c.Port&&!c.Overseas){
            int berths=sim.Links.Count(l=>l.Mode=="Sea"&&(l.A==c.Name||l.B==c.Name));
            int land=sim.Links.Count(l=>(l.Mode is "Road" or "Rail" or "Pipe") && (l.A==c.Name||l.B==c.Name));
            T(A,697,$"{berths} sea services    /    {land} inland connections",17,Mint,bold,0,397);
            T(A,724,"Build both to move cargo through this port.",16,Pale);
        }else Para(A,693,397,c.Overseas?"Choose an African city to invest in terminal facilities.":"Choose Build or Upgrade to review the cost, time and benefits. Time advances when you press Play.",16,Pale,3,4);
    }
    void StartSite(bool port){
        ResetDraft();found=true;portSite=port;focus="";city=null;
        if(port){archiveOn=false;filter.Add("Sea");}
    }
    string Nation(Vector2 p)=>shapes.FirstOrDefault(s=>s.Contains(p))?.Name??"";
    bool IsAfrican(string nation)=>nation!=""&&nation!="Lake"&&!nation.StartsWith("World")&&sim.Cities.Any(c=>!c.Overseas&&c.Country==nation);
    static double DistKm(Vector2 a,Vector2 b){
        const double r=Math.PI/180;
        double x=Math.Sin((a.X-b.X)*r/2),y=Math.Sin((a.Y-b.Y)*r/2);
        return 12742*Math.Asin(Math.Sqrt(Math.Min(1,y*y+Math.Cos(a.Y*r)*Math.Cos(b.Y*r)*x*x)));
    }
    void ChooseSite(Vector2 click){
        site=null;coastHint="";
        if(!portSite){
            var land=Nation(click);
            if(!IsAfrican(land)){Toast("Choose a site on African land.");return;}
            site=click;region=land;
        }else{
            if(click.X< -30||click.X>=65||Math.Abs(click.Y)>40){Toast("Choose a site on the African coast.");return;}
            // Snap near-shore clicks to a land sample, including when a player
            // clicks just offshore. The user confirms the exact site and country.
            var nation=Nation(click);
            bool fixedNation=IsAfrican(nation);
            var scale=new Vector2(111.2f*Mathf.Cos(Mathf.DegToRad(click.Y)),111.2f);
            bool TryPoint(Vector2 p,double reach){
                var g=Survey.Sample(p.X,-p.Y);
                if(g.Land==10)return false;
                var name=Nation(p);
                if(!IsAfrican(name)||(fixedNation&&name!=nation))return false;
                if(!seaPlanner.NearCoast(p.X,-p.Y,reach))return false;
                site=p;region=name;return true;
            }
            if(!TryPoint(click,3)){
                for(int j=1;j<=18&&!site.HasValue;j++){
                    for(int k=0;k<32;k++){
                        Vector2 p=click+Vector2.Right.Rotated(Mathf.Tau*k/32)*(j*.75f)/scale;
                        if(TryPoint(p,3))break;
                    }
                }
                if(!site.HasValue)TryPoint(click,15);
            }
            if(!site.HasValue){
                coastHint="Pick a coastal site within 15 km of the open sea. Zoom in and select a point on the shoreline.";
                Toast("No coastal site here. Click closer to the sea.");return;
            }
            double delta=DistKm(click,site.Value);
            coastHint=delta<.1?"Coastal site selected":$"Snapped {delta:0.0} km to coastal land";
        }
        if(string.IsNullOrWhiteSpace(draftName)){
            int number=sim.CountAdded+1;
            do{draftName=(portSite?"Harbour ":"Junction ")+(number++);}while(cities.ContainsKey(draftName));
        }
        if(portSite&&zoom<160){zoom=160;pan=new Vector2(609,445)-site.Value*zoom;ClampPan();}
    }
    void DrawSite(){
        string type=portSite?"port":"station";
        Para(A,293,395,portSite?"Click the African coastline. The marker snaps to nearby land. You can name the port and link it to sea and inland routes.":
            "Click a free site on African land. Name the station, then connect suppliers and customers by rail or road.",17,Pale,5);
        Cap(A,416,type+" name");
        Field(A,432,398,"draft",draftName,"Enter a unique name");
        if(site==null){
            Para(A,548,393,coastHint!=""?coastHint:portSite?"Waiting for a coastal site":"Waiting for a station site",18,Gold,4);
            if(portSite)Btn(A,687,398,47,"Show the African coast",Continent,5);
            return;
        }
        Vector2 p=site.Value;
        string name=draftName.Trim(),country=region;
        bool harbour=portSite;
        Quote Bid(bool yes)=>harbour?sim.FoundPort(name,country,p.X,-p.Y,yes):sim.Found(name,country,p.X,-p.Y,yes);
        var q=Bid(false);
        T(A,526,country,21,White,bold,0,394);
        T(A,554,$"{-p.Y:0.0000}° latitude   /   {p.X:0.0000}° longitude",16,Pale);
        if(harbour)T(A,585,coastHint,17,Mint,bold,0,397);
        var near=sim.Cities.Where(c=>!c.Overseas).MinBy(c=>DistKm(p,L(c)));
        T(A,618,$"Nearest market    {near.Name}   ·   {DistKm(p,L(near)):0.#} km",16,White,null,0,393);
        Para(A,658,392,q.Ok?(harbour?"Opens a level 1 port. Connect a coastal or overseas service and a rail or road feeder.":"Opens a level 1 station. Services are priced separately."):q.Message,17,q.Ok?Dust:Red,4);
        Btn(A,753,398,54,"Establish "+type+(q.Cost>0?"  ·  "+Money(q.Cost):""),q.Ok?()=>
            Order(harbour?"Open seaport":"Open trading post",Bid,done=>{
                Reindex();var created=sim.Cities[done.Id];
                if(harbour)OpenPort(created);else ShowCity(created);
            }):null,1);
    }

    void OpenPort(City c,string mode="Sea"){
        city=c;link=null;archiveOn=false;Panel("Connections");connectMode=mode;nearOnly=false;
        PanTo(c,Math.Clamp(zoom,20,90));
    }
    void PortConnections(){
        var c=city;
        if(c==null||!c.Port){Panel("");return;}
        StartPane("Port connections   /   Level "+c.FacilityLevel("Port"),c.Name);
        var legs=sim.Links.Where(l=>l.A==c.Name||l.B==c.Name).ToList();
        int sea=legs.Count(l=>l.Mode=="Sea"),land=legs.Count(l=>l.Mode is "Rail" or "Road" or "Pipe");
        T(A,216,$"{sea} sea services    /    {land} inland connections",18,Mint,bold,0,396);
        string[] choices={"Sea","Rail","Road","Pipe"};
        for(int i=0;i<choices.Length;i++){
            var m=choices[i];
            Btn(A+101*i,242,95,41,m,()=>{row=0;connectMode=m;nearOnly=false;},connectMode==m?1:0);
        }
        bool water=connectMode=="Sea";
        Btn(A,299,193,36,water?"African ports":"Nearest towns",()=>{nearOnly=false;row=0;},!nearOnly?2:0,"",16);
        Btn(1379,299,195,36,water?"Overseas":"My network",()=>{nearOnly=true;row=0;},nearOnly?2:0,"",16);
        var owned=sim.Links.Where(x=>x.Owned).SelectMany(l=>new[]{l.A,l.B}).ToHashSet();
        foreach(var hub in sim.Cities)
            if(hub.Created||hub.AddedStation||hub.Station||hub.Warehouse||hub.Factory||hub.AddedAirport||
                hub.Port&&(!hub.PortAtStart||hub.PortUpgrades>0))owned.Add(hub.Name);
        var list=sim.Cities.Where(d=>c!=d&&(water?d.Port&&d.Overseas==nearOnly:!d.Overseas&&(!nearOnly||owned.Contains(d.Name))))
            .OrderBy(d=>DistKm(L(c),L(d))).ToList();
        int offset=StartOf(list.Count,row,4);
        if(list.Count==0)Para(A,395,392,"No matching terminals. Select another group above or search the full directory.",18,Pale,4);
        for(int i=0;i<4&&offset+i<list.Count;i++){
            City d=list[offset+i];int y=349+i*63;
            var current=legs.FirstOrDefault(l=>l.Mode==connectMode&&(l.A==d.Name||l.B==d.Name));
            bool attached=owned.Contains(d.Name);
            bool hover=Hit(A,y,398,57,()=>{
                if(current!=null){ShowLink(current);return;}
                BeginBuild(connectMode,c);CityClick(d);if(!water)FrameDraft();
            },current==null?"Review the alignment and price":"Inspect this service");
            Box(A,y,398,57,hover?Rise:Slate,6);
            T(A+10,y+23,d.Name,18,White,bold,0,237);
            string tag=current==null?"Plan  ›":current.ReadyDays>0?current.ReadyDays+" days":"Inspect  ›";
            T(R-11,y+24,tag,16,current!=null?Mint:Gold,bold,2,116);
            T(A+10,y+46,(attached?"Your network   ·   ":"")+d.Country+"   ·   "+N(DistKm(L(c),L(d)))+" km direct",15,Pale,null,0,378);
        }
        Pager(A,603,398,list.Count,4,false);
        Btn(A,658,398,41,water?"Find a destination port":"Choose any "+connectMode.ToLowerInvariant()+" destination",()=>{BeginBuild(connectMode,c);Open("pick");focus="query";},5);
        T(A,729,water?"Sea courses are planned around land.":"Choose a site to preview the connection.",16,Dust,null,0,397);
        Btn(A,757,189,50,"Facilities",()=>{ShowCity(c,false);detail=2;},2);
        Btn(1375,757,199,50,"View services",()=>{ShowCity(c,false);detail=1;});
    }
    void FrameDraft(){
        if(buildA==null||buildB==null)return;
        var rect=new Rect2(L(buildA),Vector2.Zero).Expand(L(buildB));
        foreach(var p in via)rect=rect.Expand(new((float)p[0],-(float)p[1]));
        zoom=Math.Clamp(Math.Min(780/(.02f+rect.Size.X),500/(.02f+rect.Size.Y)),4.3f,9000f);
        pan=new Vector2(631,460)-rect.GetCenter()*zoom;ClampPan();
    }
    void ClearCourse(bool restore=true){
        if(restore&&seaControls!=null){via.Clear();via.AddRange(seaControls);}
        seaControls=null;courseFailure=courseInfo="";
    }
    void ChartCourse(){
        if(buildMode!="Sea"||buildA==null||buildB==null)return;
        ClearCourse();
        if(!buildA.Port||!buildB.Port){courseFailure="Choose ports at both ends.";return;}
        seaControls=via.ToList();
        var result=seaPlanner.Plan(buildA,buildB,seaControls);
        if(result.Via==null){courseFailure=result.Message;return;}
        courseFailure=seaPlanner.Validate(buildA,buildB,result.Via);
        if(courseFailure!="")return;
        via.Clear();via.AddRange(result.Via);
        courseInfo=result.Message;
        FrameDraft();
    }
    void ChangeBuildMode(string m){
        if(m==buildMode)return;
        ResetAlignment();
        if(m=="Sea"||buildMode=="Sea"){ClearCourse(false);via.Clear();}
        buildMode=m;filter.Add(m);
        if(m=="Sea"){
            if(buildA?.Port!=true){buildA=buildB=null;}
            if(buildB?.Port!=true)buildB=null;
            if(buildB!=null)ChartCourse();
        }else if(m=="Air"){
            if(buildA?.Airport!=true)buildA=buildB=null;
            if(buildB?.Airport!=true)buildB=null;
        }else if(buildA?.Overseas==true)buildA=buildB=null;
        else if(buildB?.Overseas==true)buildB=null;
    }
    void SeaActions(){
        Btn(A,532,190,40,"Edit course",()=>{ClearCourse();buildB=null;Toast("Add sea waypoints and pick the destination again.");},2);
        Btn(1375,532,199,40,"Auto course",()=>{ClearCourse(false);via.Clear();ChartCourse();},0,"Plan without your intermediate waypoints");
    }
}
