using Godot;
using AfricaSim;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    void Overlay(){
        Fill(0,0,W,H,Shade(Dark,.66f));
        if(modal=="confirm"){
            Box(451,260,698,380,Ink,12,Edge);
            Cap(491,306,"Operations desk");T(490,352,confirmTitle,29,White,serif,0,620);
            Para(492,397,608,confirmText,18,Pale,6);
            Btn(492,556,211,48,"Cancel",Close,3);
            Btn(719,556,388,48,"Confirm   ↵",()=>{var run=confirmed;Close();run?.Invoke();},1);
            return;
        }
        Box(207,58,1186,782,Dark,12,Edge);
        Cap(253,105,sim!=null&&page=="play"?sim.Company+"   /   "+sim.Date.ToString("dd MMM yyyy"):"Africa by Rail   /   2020 – 2220");
        string heading=modal switch{
            "compare"=>"Compare alignments",
            "pause"=>"Campaign menu","guide"=>"Field guide","money"=>"Company accounts","network"=>"Services & concessions",
            "load"=>"Open a campaign","save"=>"Save campaign","goals"=>"Company objectives","news"=>"Trade bulletin",
            "markets"=>"Markets & prices","policy"=>"Trade & geopolitics","search"=>"Find a location","pick"=>"Choose a terminal",
            "goods"=>city.Name+"  /  market","manifest"=>Names(link),"result"=>"Campaign report",
            "settings"=>"Settings","credits"=>"Data & credits","contracts"=>"Freight contracts","cargo"=>"Shipment tracker",_=>"Operations"
        };
        T(252,157,heading,34,White,serif,0,1010);
        Btn(1303,96,48,47,"×",Close,0,"Esc",24);
        Line(253,184,1347,184,Edge);
        switch(modal){
            case "compare": ComparePage();break;
            case "pause": PauseWindow();break;
            case "settings": Settings();break;
            case "credits": Credits();break;
            case "guide": Guide();break;
            case "load":case "save": Slots();break;
            case "markets":case "goods": Markets();break;
            case "network": Services();break;
            case "search":case "pick": Search();break;
            case "manifest": Manifest();break;
            case "goals": Goals();break;
            case "money":case "result": Finance();break;
            case "policy": Policy();break;
            case "news": News();break;
            case "contracts": Contracts();break;
            case "cargo": Tracker();break;
        }
    }
    void PauseWindow(){
        DrawTextureRect(land,new(253,219,678,383),false);
        Cap(253,651,"Campaign  /  "+sim.Difficulty+"   •   Seed "+sim.Seed);
        T(253,698,sim.Home+"   /   "+sim.Date.ToString("MMMM yyyy"),25,White,bold,0,658);
        T(253,741,N(sim.RailKm)+" km of railway   •   "+N(sim.LifetimeTonnes)+" t delivered",18,Pale);
        (string,Action)[] options={
            ("Resume",Close),("Save campaign",()=>Open("save")),("Load campaign",()=>Open("load")),
            ("Field guide",()=>Open("guide")),("Settings",()=>Open("settings")),("Credits",()=>Open("credits")),
            ("Main menu",()=>Confirm("Return to main menu?",autoSave?"This campaign will be autosaved.":"Autosave is off. Unsaved changes will be lost.",MainMenu)),
            ("Exit to desktop",()=>Confirm("Exit the game?",autoSave?"The current campaign will be saved.":"Unsaved progress will be lost.",QuitGame))
        };
        int i=0;foreach(var o in options){Btn(972,219+i*70,373,54,o.Item1,o.Item2,i==0?1:0,"",19);i++;}
    }
    void Settings(){
        void Toggle(int i,string name,string info,bool on,Action a){
            int y=216+86*i;
            T(255,y+23,name,21,White,bold);T(255,y+52,info,17,Pale);
            Btn(1121,y+5,223,50,on?"On":"Off",()=>{a();Preferences(true);},on?2:0);
        }
        Toggle(0,"Music","Original instrumental score",musicOn,()=>musicOn=!musicOn);
        Toggle(1,"Sound effects","Dispatch sounds, interface feedback and engines",sound,()=>sound=!sound);
        Toggle(2,"Show traffic","Show vehicles moving along booked trade routes",showTraffic,()=>showTraffic=!showTraffic);
        Toggle(3,"Map labels","Show country and town names on the atlas",labels,()=>labels=!labels);
        Toggle(4,"Automatic saves","Save periodically and when you leave the game",autoSave,()=>autoSave=!autoSave);
        Toggle(5,"Full screen","Press F11 to change display mode",GetWindow().Mode==Window.ModeEnum.Fullscreen,Fullscreen);
        Btn(1121,746,223,52,"Done",Close,1);
    }
    void Slots(){
        for(int i=0;i<=6;i++){
            int k=i,y=210+i*79;string text=Summary(i);
            Box(253,y,1092,68,Ink,6);
            T(269,y+41,SlotName(i),18,White,bold);
            T(407,y+40,text==""?"Empty":text,17,Pale,null,0,648);
            if(modal=="load"){
                if(File.Exists(Slot(k)+".bak"))Btn(1052,y+12,134,43,"Backup",()=>RequestLoad(k,true),3);
                Btn(1197,y+12,130,43,"Load",text!=""?()=>RequestLoad(k):null,2);
            }else Btn(1168,y+12,158,43,k==0?"Automatic":"Save",k==0?null:()=>{
                void Write(){if(SaveGame(k))Close();}
                if(text!="")Confirm("Replace "+SlotName(k)+"?",text+"\nAn earlier copy will be kept.",Write);else Write();
            },1);
        }
        T(254,793,"F5   Quick save     /     F9   Load quick save     /     Backups hold the previous version of a slot.",16,Dust);
    }
    void RequestLoad(int k,bool backup=false){
        if(page=="play")Confirm("Open another campaign?","Unsaved changes will be lost.",()=>LoadGame(k,backup));else LoadGame(k,backup);
    }
    void Credits(){
        string[] items={
            "World atlas   /   © OpenStreetMap contributors, ODbL 1.0. Natural Earth. NASA Blue Marble, July 2004. Modified Copernicus land cover, 2020. GMT relief. See data credits in the game folder.",
            "Trade model   /   The opening economy draws on 2020 product and trading patterns. Regional volumes, infrastructure, cities and tariffs are simplified or estimated. Future outcomes and unscheduled crises are fictional.",
            "Historical context   /   African Union, East African Community, UNCTAD, FAOSTAT, World Bank WITS and Northern Corridor Transport Observatory. Boundaries and place labels are shown for gameplay.",
            "Production   /   Godot Engine 4.8 .NET, C# and original procedural 3D scenes. Menu art created with the built-in image generation tool. This is an independent railway strategy game."
        };
        for(int i=0;i<items.Length;i++){Cap(254,244+i*117,"0"+(i+1),Gold);Para(322,245+i*117,997,items[i],19,Pale,3);}
        Btn(255,715,366,54,"OpenStreetMap attribution",()=>OS.ShellOpen("https://www.openstreetmap.org/copyright"));
        Btn(638,715,326,54,"Godot licence",()=>OS.ShellOpen("https://godotengine.org/license/"));
        Btn(984,715,362,54,"Back",Close,1);
    }
    readonly (string title,string body)[] tutorials={
        ("Explore the 2020 map","Press H for the January 2020 map. Zoom in to see roads, sidings and local streets. Click a line or town to inspect the site. Use F and choose All places to look up mapped settlements and stations. D opens a local 3D district. Use arrow keys to move, drag to rotate and scroll to zoom. V switches to a bird’s-eye view.\n\nPress H again to manage freight. Some mapped lines have no freight service. Some simulated routes include estimated links. Check each service for its source."),
        ("Cost your route","Press T to cycle through elevation, land use and the works cost map. Move the pointer to read local height and slope. Press B and select two terminals. Compare routes shows your draft, available mapped corridors and possible terrain detours.\n\nA longer route can avoid steep grades or wetlands. A reused corridor gets a cost allowance for existing works. Inspect its profile, choose an alignment and confirm the final quote. Look at the station and facility prices too. They include local site work."),
        ("Dispatch trains","Open a railway and choose Signals or press S. The clock can run at six simulated minutes per second. Select a block on the map or in the list. A and B are the endpoints in the order shown. Red means stop, yellow warns of a protected block ahead and green permits travel.\n\nHold a block on your railway to stop new entries. Admitted trains clear first. Release it to resume traffic. Delays can cost wages and missed deliveries. Upgrades reduce clearance time. Follow in 3D shows a representative local view."),
        ("Run your first line","Start in any African market. Your company receives an initial concession and a station. The clock begins paused. Select Manage line and inspect its monthly margin and freight.\n\nPress Space to begin. Payments arrive as shipments reach their next stops. Watch the map change, or choose Follow in 3D. Drag to orbit. Press V for a bird’s-eye view in 3D or satellite imagery on the atlas.\n\nTry building a new connection to a nearby town with an unmet need. Complete objectives for cash rewards."),
        ("Build & connect","Press B. Pick an origin and destination, then choose Shape route to add, move and round bends. Apply the shape to see the quote. Compare routes shows the mapped and terrain alternatives.\n\nUse New port or press P and click the shoreline. Connect port offers African or overseas sea services and inland rail, road or pipeline links to your network. Pay for each route separately. Cargo can transfer once both services open.\n\nChoose a town and open Facilities to build or upgrade stations, ports, warehouses, factories and airports."),
        ("Freight markets","Open Markets. A surplus is a source of exports. A deficit means a buyer needs more cargo. The winning offer depends on the seller’s price, transport, transfer costs, duties and delays. Markets allocate at the start of each month.\n\nCarriers share the network. Cargo can connect through roads, rail, sea, pipelines or flights. Your revenue is the fee earned on the legs you operate. It can take months for a newly commissioned route to reach a profitable mix of goods."),
        ("Capacity & profit","Open Network. Click a service for its manifest or to buy a concession. Compare revenue, costs and two-way capacity. Adding trains can increase frequency. Upgrades raise your maximum throughput. Electrification protects you from fuel shocks.\n\nA lower rate can win volume. A higher one can increase profit but drive business to a rival. New terms apply to future bookings. Avoid paying for unused equipment, and watch ongoing maintenance."),
        ("Politics & risk","The world starts in January 2020. Trade tensions, border inspections, pandemic restrictions, energy shocks and crop failures affect routes and cargo prices. Check the trade bulletin.\n\nPolicy shows disruption expiry dates. Negotiate a five-year freight accord, buy disruption insurance or find an alternative route. Agreements cannot reopen an embargoed crossing. Compare identical world seeds with AfCFTA on and off when creating campaigns."),
        ("Two centuries","Grow the company until January 2220. Reliable transport, jobs and investment affect settlements. Energy demand, technology and industrial needs change. Finance shows yearly activity and loans. Avoid carrying negative cash for 90 days. Sandbox ignores bankruptcy.\n\nSave before a major investment. Use the same seed for comparison games. Review your final cash position, assets and freight totals in the campaign report."),
        ("Controls","Space   Play or pause       1 – 5   Time speeds\nDrag   Move map             Scroll   Zoom or page lists\nArrow keys   Pan             Home   Headquarters\nB   Build a route             F   Find a place\nM   Markets                    Tab   Network\nF5   Quick save               F9   Load quick save\nV   Satellite or overhead   Esc   Back\nF1   Guide                     F11   Full screen\n\nClick the five map colours to filter modes. The green or amber marks highlight stations. Click on a city label, a route or moving freight to inspect it.")
    };
    void Guide(){
        for(int i=0;i<tutorials.Length;i++){int x=i;Btn(254,205+i*60,284,49,tutorials[i].title,()=>guide=x,guide==i?2:0);}
        Cap(591,252,"Field guide   /   "+(guide+1).ToString("00"),Gold);
        T(591,305,tutorials[guide].title,29,White,serif);Para(591,351,741,tutorials[guide].body,20,Pale,14,9);
        Btn(1110,751,234,51,guide==tutorials.Length-1?"Done":"Next chapter  ›",()=>{if(guide==tutorials.Length-1){guide=0;Close();}else guide++;},1);
    }
    void Headers(int y,params (int x,string s)[] hs){foreach(var h in hs)Cap(h.x,y,h.s,Dust,15);}
    bool DataRow(int i,int y,Action act=null,int h=45){
        bool over=Hit(252,y,1095,h,act);
        Fill(252,y,1095,h,over?Rise:i%2==0?Ink:Shade(Slate,.4f));return over;
    }
    void Search(){
        bool places=modal=="search"&&modalTab==1;
        Field(254,208,700,"query",query,places?"Find a village, town, suburb or station":"Search by town, country or product");
        if(modal=="pick")Cap(985,241,buildMode=="Sea"?"Seaports only":buildMode=="Air"?"Airports only":"Route planner");
        else{
            Btn(969,208,155,48,"Markets",()=>{modalTab=0;modalRow=0;focus="query";},places?0:2);
            Btn(1134,208,211,48,"All places  •  2020",()=>{modalTab=1;modalRow=0;focus="query";},places?2:0);
        }
        if(places){SearchDirectory();return;}
        var terminals=sim.Cities.AsEnumerable();
        if(modal=="pick")terminals=terminals.Where(c=>c!=buildA&&(buildMode switch{
            "Sea"=>c.Port&&!(buildA?.Overseas==true&&c.Overseas),
            "Air"=>c.Airport&&!(buildA?.Overseas==true&&c.Overseas),
            _=>!c.Overseas
        }));
        var list=SearchCities(terminals.OrderBy(c=>c.Country).ThenBy(c=>c.Name));
        Headers(294,(268,"Location"),(509,"Country"),(730,"Population"),(887,"Goods"),(1162,"Links"));
        int n=9,off=StartOf(list.Count,modalRow,n);
        for(int i=0;i<n&&i+off<list.Count;i++){
            var c=list[off+i];int y=310+i*48;
            DataRow(i,y,()=>{
                bool pick=modal=="pick";Close();
                  if(pick){CityClick(c);if(buildB==null)PanTo(c,Math.Max(zoom,20));else if(buildMode!="Sea")FrameDraft();}
                else ShowCity(c);
            });
            T(268,y+29,c.Name,18,White,bold,0,229);T(509,y+29,c.Country,17,Pale,null,0,203);T(730,y+29,N(c.Population),17);
            T(887,y+29,string.Join(", ",c.Goods),17,Gold,null,0,258);
            T(1162,y+29,(c.Rail?"Rail  ":"")+(c.Port?"Port  ":"")+(c.Airport?"Air":""),16,Mint);
        }
        Pager(253,764,1092,list.Count,n);
    }
    void Tabs(string[] names,int x=254,int w=182){
        for(int i=0;i<names.Length;i++){
            int a=i;
            Btn(x+(w+8)*i,209,w,47,names[i],()=>{modalTab=a;modalRow=0;},modalTab==a?2:0);
        }
    }
    void Services(){
        Tabs(new[]{"My services","For sale","Building","All"},254,153);
        Field(919,208,427,"query",query,"Search routes or modes");
        var list=sim.Links.Where(l=>(modalTab==3||modalTab==0&&l.Owned||modalTab==1&&!l.Owned||modalTab==2&&l.ReadyDays>0)&&Has(Names(l)+" "+l.Mode+" "+l.Freight+" "+l.Rival,query)).OrderByDescending(l=>l.Profit).ToList();
        Headers(292,(266,"Route"),(604,"Mode"),(702,"Status"),(902,"Bookings"),(1036,"Load"),(1150,"Margin"));
        int n=9,off=StartOf(list.Count,modalRow,n);
        for(int i=0;i<n&&off+i<list.Count;i++){
            var l=list[off+i];int y=309+48*i;DataRow(i,y,()=>{Leave3D();ShowLink(l);});
            T(266,y+29,Names(l),17,White,bold,0,319);T(604,y+29,l.Mode,17,Tone(l.Mode),bold);
            T(702,y+29,l.ReadyDays>0?l.ReadyDays+" d to open":l.Status,17,Pale,null,0,190);
            T(902,y+29,N(l.Tonnes)+" t",17);T(1036,y+29,Percent(l.Load),17);
            T(1150,y+29,Money(l.Profit),18,Sign(l.Profit),mono);T(1323,y+29,"›",22);
        }
        if(list.Count==0)T(270,364,modalTab==2?"No route construction in progress.":"No matching services.",19,Dust);
        Pager(253,764,1092,list.Count,n);
    }
    void Markets(){
        bool local=modal=="goods";
        Tabs(new[]{"Surpluses","Deficits","Prices"},254,155);
        Field(836,208,510,"query",query,"Search commodities or markets");
        var rows=sim.Cities.Where(c=>!local||c==city).SelectMany(c=>c.Markets.Select(m=>(c,m))).Where(p=>Has(p.c.Name,query)||Has(p.c.Country,query)||Has(p.m.Good,query));
        var list=rows.OrderByDescending(p=>modalTab==0?p.m.Supply-p.m.Demand:modalTab==1?p.m.Demand-p.m.Supply:p.m.Price).ToList();
        Headers(293,(266,"Market"),(473,"Product"),(628,"$/tonne"),(744,"Supply t"),(869,"Demand t"),(993,"Net t"),(1110,"Trade partner"));
        int n=9,off=StartOf(list.Count,modalRow,n);
        for(int i=0;i<n&&off+i<list.Count;i++){
            var (c,m)=list[off+i];int y=309+48*i;
            DataRow(i,y,()=>{Leave3D();ShowCity(c);});
            T(266,y+29,c.Name,17,White,bold,0,197);T(473,y+29,m.Good,17,Gold);
            T(628,y+29,Money(m.Price),17);T(744,y+29,N(m.Supply),17);T(869,y+29,N(m.Demand),17);
            T(993,y+29,N(m.Supply-m.Demand),17,Sign(m.Supply-m.Demand));
            string partner=m.Supply>m.Demand?m.Destination:m.Source;
            T(1110,y+29,partner==""?"Local / open":partner,17,Pale,null,0,214);
        }
        Pager(253,764,1092,list.Count,n);
    }
    void Manifest(){
        var l=link;
        Cap(257,237,"Capacity per direction  "+N(l.Capacity)+" t     /     Revenue  "+Money(l.Revenue)+"     /     Costs  "+Money(l.Costs));
        var list=sim.Traffic.Where(s=>s.LinkId==l.Id&&s.Start+s.Duration>sim.DayIndex).OrderBy(s=>s.Start).ToList();
        Headers(290,(266,"Commodity"),(437,"Full journey"),(840,"Tonnes"),(970,"Arrival"),(1144,"Stage"));
        int n=9,off=StartOf(list.Count,modalRow,n);
        for(int i=0;i<n&&off+i<list.Count;i++){
            var s=list[off+i];int y=309+48*i;DataRow(i,y,()=>Track(s));
            T(266,y+29,s.Good,18,Gold,bold);T(437,y+29,s.Origin+" → "+s.Destination,17,White,null,0,378);
            T(840,y+29,N(s.Tonnes),17);T(970,y+29,new DateTime(2020,1,1).AddDays(s.Start+s.Duration).ToString("dd MMM yyyy"),17);
            T(1144,y+29,s.Start>sim.DayIndex?"Booked":"In transit",17,Mint);
        }
        if(list.Count==0)Para(266,367,835,"No upcoming loads. The next booking round opens on the first of the month. Check tariffs and demand at each endpoint.",20);
        Pager(253,764,1092,list.Count,n);
    }
}
