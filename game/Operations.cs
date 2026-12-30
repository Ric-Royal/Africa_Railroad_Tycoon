using Godot;
using AfricaSim;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    Journey journey;
    SubViewport view;
    void Bar(){
        Fill(0,0,W,78,Dark);Fill(0,77,W,2,Edge);
        Brand(23,15);
        if(Hit(16,7,266,64,()=>Open("pause"),"Game menu   /   Esc"))Line(24,70,255,70,Gold,2);
        void Top(int x,string key,string val,Color col,string destination){
            Cap(x,27,key,Dust,14);T(x,57,val,23,col,bold,0,160);
            if(Hit(x-5,6,153,62,()=>Open(destination)))Line(x,70,x+128,70,col,2);
        }
        Top(321,"Cash",Money(sim.Cash),Sign(sim.Cash),"money");
        Top(477,"Monthly margin",Money(sim.Profit),Sign(sim.Profit),"money");
        Top(661,"Booked freight",N(sim.Tonnes)+" t",White,"network");
        Top(853,"Network",sim.OwnedCount+(sim.OwnedCount==1?" service":" services"),White,"network");
        Line(1025,14,1025,64,Edge);
        Cap(1049,29,sim.Ended?"Complete":freeze||rate==0?"Paused":SlowRail?"Dispatch":"Running",Gold,15);
        T(1048,57,sim.Date.ToString("dd MMM yyyy"),22,White,bold);
        Btn(1211,17,53,44,rate==0?"▶":"Ⅱ",Pause,1,"Play or pause   /   Space",19);
        for(int i=1;i<=5;i++){
            int n=i;
            Btn(1274+(n-1)*61,17,56,44,SlowRail&&n==1?"Slow":speedNames[n],()=>SetSpeed(n),rate==n?2:0,$"Up to {speeds[n]} days per second   /   {n}",15);
        }
        Fill(0,836,W,64,Dark);Fill(0,836,W,1,Edge);
        Btn(17,849,148,39,"Bulletin  "+sim.Incidents.Count,()=>Open("news"),sim.Incidents.Count>0?1:0);
        if(sim.News.Count>0){
            T(185,875,sim.News[0].Title+"    /    "+sim.News[0].Text,17,Pale,null,0,1045);
            Hit(181,846,1050,44,()=>Open("news"));
        }
        Btn(1250,849,102,39,"Guide",()=>Open("guide"),3,"F1");
        Btn(1361,849,95,39,"Save",()=>Open("save"),3,"F5 quick save");
        Btn(1465,849,117,39,"Menu",()=>Open("pause"));
        if(view!=null)return;
        Box(16,99,122,579,Shade(Dark,.97f),9,Edge);
        string[] labelsNav={"Home","Build","Network","Markets","Contracts","Finance","Policy","Goals","Find","Layers"};
        for(int i=0;i<labelsNav.Length;i++){
            string title=labelsNav[i]; int y=105+i*57;
            Action a=title switch{
                "Home"=>CenterHome,"Build"=>()=>BeginBuild("Rail"),"Find"=>()=>{Open("search");focus="query";},"Finance"=>()=>Open("money"),
                "Layers"=>()=>Panel("Layers"),_=>()=>Open(title.ToLowerInvariant())
            };
            bool sel=panel==title;
            bool over=Hit(22,y,110,55,a);
            if(sel||over)Box(22,y,110,55,sel?Rise:Slate,5);
            string symbol=new[]{"⌂","+","⇄","▥","✓","$","◎","★","⌕","≋"}[i];
            T(77,y+25,symbol,23,sel?Gold:Mint,bold,1);T(77,y+49,title,16,White,bold,1);
        }
        Btn(17,693,55,47,"−",()=>Zoom(.75f,new Vector2(WidthMap/2,438)),3,"Zoom out",23);
        Btn(82,693,55,47,"+",()=>Zoom(1.33f,new Vector2(WidthMap/2,438)),3,"Zoom in",23);
        Btn(17,749,120,35,"Africa",Continent,3);
        Btn(17,792,120,35,"World",Globe,3);
        Box(156,100,430,46,Shade(Dark,.93f),7);
        LayerButtons();
        for(int i=0;i<5;i++){
            string m=modes[i];int x=167+i*84;
            if(Hit(x,101,80,44,()=>{if(!filter.Add(m))filter.Remove(m);},(filter.Contains(m)?"Hide ":"Show ")+m+" services"))Fill(x,140,76,2,White);
            DrawCircle(new(x+8,123),5,filter.Contains(m)?Tone(m):Edge);
            T(x+21,129,m,16,filter.Contains(m)?White:Dust,bold);
        }
    }
    const int A=1176,R=1574;
    void Metric(int y,string name,string value,Color? color=null){
        T(A,y,name,17,Pale);T(R,y,value,18,color??White,bold,2,244);
    }
    void StartPane(string sub,string title){
        Cap(A,120,sub);T(A,162,title,28,White,serif,0,395);Line(A,182,R,182,Edge);
        Btn(1538,92,39,35,"×",()=>Panel(""),0,"Close panel",22);
    }
    void RailPanel(){
        if(panel=="")return;
        Fill(X,79,450,757,Shade(Dark,.97f));Line(X,79,X,835,Edge);
        switch(panel){
            case "Home": HomePane();break;
            case "City": CityPane();break;
            case "Connections": PortConnections();break;
            case "Service": ServicePane();break;
            case "Dispatch": DispatchPane();break;
            case "Archive": ArchivePane();break;
            case "Build": BuildPane();break;
            case "Layers": LayerPane();break;
        }
    }
    void HomePane(){
        StartPane("Company headquarters",sim.Company);
        T(A,220,sim.Home+"  /  "+cities[sim.Home].Country,21,Gold,bold,0,395);
        Metric(263,"Company value",Money(sim.Equity));Metric(295,"Owned railway",N(sim.RailKm)+" km");
        Metric(327,"Delivered",N(sim.LifetimeTonnes)+" t");
        Line(A,349,R,349,Edge);
        Link first=sim.Links.Where(l=>l.Owned).OrderByDescending(l=>l.Profit).FirstOrDefault();
        if(first!=null){
            Cap(A,383,sim.OwnedCount==1?"Your first service":"Best monthly margin");
            Box(A,400,398,118,Slate);
            T(A+14,435,Names(first),20,White,bold,0,364);
            T(A+14,467,first.Mode+"   /   "+N(first.Km)+" km   /   "+first.Status,17,Tone(first.Mode),null,0,362);
            T(A+14,498,N(first.Tonnes)+" t booked   •   "+Money(first.Profit)+" margin",17,Pale);
            Btn(A,529,188,46,"Manage line",()=>ShowLink(first),1);
            Btn(1376,529,198,46,"Follow in 3D",()=>{ShowLink(first);Follow(first);},2);
        }
        if(sim.ActiveContract is Contract job){
            Cap(A,617,"Contract   /   "+job.Good);
            T(A,650,job.Customer+"   •   "+job.Deadline.ToString("dd MMM yyyy"),19,White,bold,0,398);
            Meter(A,670,398,job.Progress,Gold);
            T(A,710,N(job.Delivered)+" / "+N(job.Tonnes)+" t   •   "+Money(job.Reward)+" reward",18,Pale);
            Hit(A,594,398,135,()=>Open("contracts"),"View contract terms");
        }else{
            Cap(A,617,"Next move");
            Para(A,650,395,sim.DayIndex<32?"Press Space to start. Drag the map and scroll to zoom. Open Contracts for 90-day jobs or select a town for new business.":"Inspect orders at busy terminals. Upgrade crowded services or extend the network to a new market.",18,Pale,4);
        }
        Btn(A,757,190,51,"Home station",()=>ShowCity(cities[sim.Home]));
        Btn(1376,757,198,51,"Build a route",()=>BeginBuild("Rail",cities[sim.Home]),1);
    }
    void CityPane(){
        if(city==null){Panel("");return;}
        var c=city;
        StartPane(c.Overseas?"Overseas market":c.Country,c.Name);
        T(A,215,N(c.Population)+" people    /    "+(c.Population/(double)Math.Max(1,c.PopulationStart)-1).ToString("+0.0%;-0.0%;0%")+" since 2020",17,White);
        T(A,248,string.Join("   •   ",c.Goods),18,Gold,bold,0,393);
        Btn(A,270,127,43,"Markets",()=>detail=0,detail==0?2:0);
        Btn(1311,270,126,43,"Services",()=>{row=0;detail=1;},detail==1?2:0);
        Btn(1445,270,129,43,"Facilities",()=>detail=2,detail==2?2:0);
        if(detail==0){
            Metric(359,"Local prosperity",Percent(c.Prosperity));
            Metric(392,"Needs met",Percent(c.Satisfaction));
            Cap(A,441,"Commodity");Cap(1448,441,"$/t",Dust,15,2);Cap(R,441,"Balance",Dust,15,2);
            int i=0;foreach(var m in c.Markets.OrderByDescending(v=>Math.Abs(v.Supply-v.Demand)).Take(6)){
                int y=479+i++*33;T(A,y,m.Good,18);T(1448,y,Money(m.Price),17,Pale,mono,2);
                T(R,y,N(m.Supply-m.Demand)+" t",17,Sign(m.Supply-m.Demand),mono,2);
            }
            Btn(A,681,398,45,"All goods & trading partners",()=>Open("goods"));
        } else if(detail==1){
            var all=sim.Links.Where(l=>l.A==c.Name||l.B==c.Name).OrderByDescending(l=>l.Owned).ToList();
            int off=StartOf(all.Count,row,5);
            for(int i=0;i<5&&off+i<all.Count;i++){
                Link l=all[off+i];int y=335+i*67;
                bool over=Hit(A,y,398,61,()=>ShowLink(l));Box(A,y,398,61,over?Rise:Slate,6);
                T(A+12,y+25,l.A==c.Name?l.B:l.A,18,White,bold,0,260);
                T(R-14,y+25,l.Mode,16,Tone(l.Mode),bold,2);
                T(A+12,y+48,(l.Owned?"Owned":l.Rival)+"   /   "+N(l.Km)+" km   /   "+N(l.Tonnes)+" t",16,Pale);
            }
            Pager(A,682,398,all.Count,5,false);
        }else{
            Facilities(c);
        }
        if(c.Port&&!c.Overseas)Btn(A,757,190,51,"Connect port",()=>OpenPort(c),1,"Build rail, road, pipeline or shipping connections");
        else Btn(A,757,190,51,"Build from here",()=>BeginBuild(c.Overseas?"Sea":"Rail",c),1);
        Btn(1376,757,198,51,c.Overseas?"Find a market":"3D district",()=>{if(c.Overseas)Open("markets");else OpenDistrict(L(c));},2);
    }
    void ServicePane(){
        Link l=link;
        StartPane(l.Mode+"   /   "+N(l.Km)+" km   /   "+(l.Owned?"Your service":l.Rival),Names(l));
        T(A,214,l.ReadyDays>0?"Construction • "+l.ReadyDays+" days left":l.Status+"  /  "+l.Equipment,18,l.Active?Mint:Red,bold,0,394);
        T(A,246,l.Units+" units   •   "+(l.Mode=="Rail"?l.Gauge+"  •  ":"")+"Level "+l.Level+"   •   "+l.Condition.ToString("0")+"% condition",17,Pale);
        Metric(285,"Booked",N(l.Tonnes)+" t  /  "+Percent(l.Load));
        Meter(A,297,398,l.Load,l.Load>.82?Gold:Mint);
        Metric(337,"Monthly margin",Money(l.Profit),Sign(l.Profit));
        Metric(367,"Main cargo",string.IsNullOrWhiteSpace(l.Freight)?"Seeking orders":l.Freight);
        Btn(A,390,193,46,"Follow in 3D",l.ReadyDays==0?()=>Follow(l):null,2);
        if(l.Mode=="Rail"){
            Btn(1376,390,97,46,"Manifest",()=>Open("manifest"),0,"",15);
            Btn(1479,390,95,46,"Signals",l.ReadyDays==0?()=>InspectDispatch(l):null,1,"S   /   Dispatch and signalling",16);
        }else Btn(1380,390,194,46,"Manifest",()=>Open("manifest"));
        if(!l.Owned){
            Para(A,485,390,"The concession includes vehicles, freight contracts and operating rights. Check monthly costs and usage before taking over.",18,Pale,5);
            Metric(609,"Booked revenue",Money(l.Revenue));Metric(641,"Operating costs",Money(l.Costs));
            var q=sim.Acquire(l.Id);
            Btn(A,681,398,52,"Acquire for "+Money(q.Cost),()=>Order("Acquire concession",b=>sim.Acquire(l.Id,b)),1);
        }else{
            Adjust(458,"Tariff",Percent(l.Rate)+"   /   "+Money(l.Fare)+"/t",n=>sim.SetRate(l.Id,l.Rate+.05*n));
            Adjust(509,l.Mode=="Pipe"?"Pump days":"Trips / month",l.Departures+" of "+l.MaxDepartures,n=>sim.SetService(l.Id,l.Departures+n*Math.Max(1,l.MaxDepartures/20),l.AutoMaintain));
            Btn(A,568,191,43,"Add equipment",()=>Order("Increase fleet",b=>sim.BuyUnit(l.Id,b)),0,"Add one operating unit");
            Btn(1378,568,196,43,"Upgrade line",()=>Order("Upgrade service",b=>sim.Upgrade(l.Id,b)),0);
            Btn(A,620,191,43,"Repair",()=>Order("Maintain fleet",b=>sim.Maintain(l.Id,b)));
            Btn(1378,620,196,43,l.AutoMaintain?"Auto repair  •  On":"Auto repair  •  Off",()=>sim.SetService(l.Id,l.Departures,!l.AutoMaintain),l.AutoMaintain?5:0);
            Btn(A,672,191,43,l.Active?"Suspend":"Resume",()=>sim.SetActive(l.Id,!l.Active),3);
            if(l.Mode=="Rail")Btn(1378,672,196,43,l.Electrified?"Electrified":"Electrify",l.Electrified?null:()=>Order("Electrification",b=>sim.Electrify(l.Id,b)),1);
            else Btn(1378,672,196,43,"Route accounts",()=>Open("manifest"));
            if(l.Mode=="Rail"){
                T(A,743,l.PendingVia==null?Provenance(l):"Track works in progress",15,Dust,null,0,210);
                Btn(1390,720,184,34,l.PendingVia!=null?"Realigning":"Reshape track",l.ReadyDays==0&&l.PendingVia==null&&!sim.Ended?()=>StartRealignment(l):null,2,"Change the route of this railway. The existing terminal names stay the same.",16);
            }else T(A,742,Provenance(l),16,Dust,null,0,396);
        }
        if(!l.Owned)T(A,749,Provenance(l),15,Dust,null,0,396);
        Btn(A,760,191,45,l.A,()=>ShowCity(cities[l.A]));
        Btn(1378,760,196,45,l.B,()=>ShowCity(cities[l.B]));
    }
    void Adjust(int y,string title,string value,Action<int> change){
        T(A,y+27,title,17,Pale);T(1439,y+27,value,17,White,bold,2,152);
        Btn(1451,y,56,40,"−",()=>change(-1));Btn(1516,y,58,40,"+",()=>change(1));
    }
    void BuildPane(){
        if(DrawShapePane())return;
        StartPane("Engineering",found?portSite?"Establish a seaport":"New station":"Plan construction");
        Btn(A,207,113,45,"Route",()=>BeginBuild(buildMode),!found?2:0);
        Btn(1297,207,138,45,"New station",()=>StartSite(false),found&&!portSite?2:0);
        Btn(1443,207,131,45,"New port",()=>StartSite(true),found&&portSite?2:0,"P   /   Establish a port on the coast");
        if(found){DrawSite();return;}
        for(int i=0;i<5;i++){
            string m=modes[i];
            Btn(A+81*i,277,74,42,m,()=>ChangeBuildMode(m),m==buildMode?1:0);
        }
        Cap(A,361,"From");Btn(A,375,398,44,buildA?.Name??"Select origin  ›",()=>{ResetAlignment();ClearCourse(false);buildA=buildB=null;via.Clear();Open("pick");focus="query";},3);
        Cap(A,454,"To");Btn(A,468,398,44,buildB?.Name??"Select destination  ›",buildA==null?null:()=>{ResetAlignment();ClearCourse();buildB=null;Open("pick");focus="query";},3);
        bool comparable=buildB!=null&&buildMode is ("Rail" or "Road" or "Pipe")&&!sim.Links.Any(l=>l.Mode==buildMode&&(l.A==buildA.Name&&l.B==buildB.Name||l.A==buildB.Name&&l.B==buildA.Name));
        if(comparable)ShapeBar();
        else if(buildMode=="Sea"&&buildB!=null)SeaActions();
        else {
            Btn(A,532,191,40,"Undo point",via.Count==0?null:()=>{ResetAlignment();if(via.Count>0)via.RemoveAt(via.Count-1);buildB=null;});
            Btn(1378,532,196,40,"Reset route",()=>BeginBuild(buildMode));
        }
        if(buildB==null){
            Para(A,618,397,buildMode=="Sea"?"Choose two ports. The planner finds a sea course. You can add stops in open water before picking the destination.":buildMode=="Air"?"Choose two cargo airports to open a flight.":"Select two terminals, then choose Shape route to draw and drag bends. Or click open ground before selecting the destination.",17,Pale,5);
            T(A,758,via.Count+" waypoints   •   "+buildMode+" service",18,Gold,bold);
        }else{
            Quote Preview(bool commit)=>sim.Build(buildA.Name,buildB.Name,buildMode,via,commit,currentPlan?.Reuse==true);
            var q=Preview(false);
            if(buildMode=="Sea"&&courseFailure!=""&&q.Ok){q.Ok=false;q.Message=courseFailure;}
            if(q.Ok&&Survey.Terrain!=null&&buildMode is "Rail" or "Road" or "Pipe"){
                var elevation=Survey.For(buildA,buildB,via,buildMode);
                T(A,605,N(q.Km)+" km   •   "+q.Days+" days   •   Earthworks +"+Percent(elevation.Factor-1),16,White,bold,0,395);
                float high=Math.Max(90,elevation.Profile.Max());
                for(int i=0;i<136;i++){
                    float h=Math.Clamp(elevation.Profile[(elevation.Profile.Count-1)*i/135]/high,0,1)*53;
                    Fill(A+i*2.92f,673-h,3,Math.Max(1,h),h>39?Gold:Mint);
                }
                T(A,705,"Peak "+N(elevation.High)+" m   /   "+N(elevation.SteepKm)+" km steep   /   "+elevation.Crossings+" crossings",16,Pale,null,0,397);
                T(A,730,$"Slope +{elevation.SlopeCost:0%}   Water +{elevation.BridgeCost:0%}   Land +{elevation.LandCost:0%}",16,Dust);
            }else{
                Metric(611,"Distance",N(q.Km)+" km");Metric(642,"Build time",q.Days+" days");
                Para(A,675,397,q.Ok&&buildMode=="Sea"?"Includes ships and berth rights. "+courseInfo:q.Message,16,q.Ok?Pale:Red,4,4);
            }
            var existing=sim.Links.FirstOrDefault(l=>l.Mode==buildMode&&(l.A==buildA.Name&&l.B==buildB.Name||l.A==buildB.Name&&l.B==buildA.Name));
            if(existing!=null)Btn(A,757,398,52,"Inspect existing route",()=>ShowLink(existing),1);
            else Btn(A,757,398,52,"Commission  •  "+Money(q.Cost),q.Ok?()=>{
                string why=CrossCheck();if(why!=""){Toast(why);return;}
                Order("Commission "+buildMode,Preview,done=>{RememberShape(sim.Links[done.Id]);Reindex();ShowLink(sim.Links[done.Id]);});
            }:null,1);
        }
    }
    void Follow(Link l){
        Leave3D();link=l;
        view=new SubViewport{Size=new Vector2I(1600,900),OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(view);journey=new Journey();view.AddChild(journey);
        City a=cities[l.A],b=cities[l.B];
        var leg=l.Mode=="Rail"?CurrentTrain(l):sim.Shipments.FirstOrDefault(x=>x.LinkId==l.Id);
        if(l.Mode=="Rail"){trackedTrain=leg?.Id??-1;dispatchClock=true;}
        if(leg?.From==l.B)(a,b)=(b,a);
        journey.Configure(l.Mode,a.Name,b.Name,leg?.Good??l.Freight,a.Lat,a.Lon,a.Port,a.Population,sim.Date.Year,l.Electrified);
        if(l.Mode=="Rail"&&leg!=null&&sim.TrainState(leg.Id,frac) is TrainReading initial)
            journey.SetSignal(initial.Aspect,initial.DistanceKm*1000,initial.SpeedKph==0);
        if(rate==0&&!sim.Ended)SetSpeed(1);
        Chime(1);
    }
    void Leave3D(){
        if(view!=null){view.QueueFree();view=null;journey=null;district=null;}
    }
    void DrawJourney(){
        DrawTextureRect(view.GetTexture(),new(0,0,W,H),false);
        Btn(28,105,179,52,"‹   Back to map",Leave3D,3);
        Btn(1369,105,207,52,journey.Overhead?"Side view   V":"Bird’s-eye view   V",journey.ToggleOverhead,journey.Overhead?2:3);
        Box(28,605,542,201,Shade(Dark,.95f),9,Edge);
        Cap(50,643,link.Mode+"   /   Service "+(link.Id+1)+"    •    "+link.Status);
        T(50,687,Names(link),26,White,serif,0,484);
        var s=link.Mode=="Rail"?CurrentTrain(link):sim.Shipments.FirstOrDefault(m=>m.LinkId==link.Id);
        var r=link.Mode=="Rail"&&s!=null?sim.TrainState(s.Id,frac):null;
        if(link.Mode=="Rail")SignalHUD(s,r);
        Locator(link,s,r);
        T(50,727,s==null?"Route view   /   No active shipment":s.Good+"   •   "+N(s.Tonnes)+" t   /   "+s.From+" → "+s.To,18,Pale,null,0,490);
        if(s!=null)Meter(50,758,495,r?.Progress??s.Progress+frac/Math.Max(1,s.Days),Gold,9);
        Box(1143,757,433,47,Shade(Dark,.87f),6);
        T(1359,787,journey.Overhead?"Drag to rotate   •   Scroll to zoom   •   Esc to exit":"Drag to orbit   •   Scroll to zoom   •   Esc to exit",17,White,bold,1);
    }
}
