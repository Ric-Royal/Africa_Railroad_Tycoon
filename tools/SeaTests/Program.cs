using AfricaSim;
using System.Diagnostics;
using System.Text.Json;
using System.Text;

Console.OutputEncoding=Encoding.UTF8;
var json=File.ReadAllText(args.Length>0?args[0]:"game/data/world.json");
var sim=JsonSerializer.Deserialize<Campaign>(json,new JsonSerializerOptions { PropertyNameCaseInsensitive=true, IncludeFields=true });
var ports=sim.Cities.Where(c=>c.Port).ToDictionary(c=>c.Name);
var watch=Stopwatch.StartNew();
var planner=new SeaPlanner(json);
Console.WriteLine($"Mesh built in {watch.ElapsedMilliseconds} ms, live managed memory {GC.GetTotalMemory(true)/1e6:0.0} MB.");
int failed=0,tested=0;
double peak=0;
void Require(bool ok,string message){
    if(ok)return;
    Console.WriteLine($"FAILED {message}"); failed++;
}
double Distance(City a,City b,List<double[]> via) {
    const double d=Math.PI/180;
    double lon=a.Lon,lat=a.Lat,result=0;
    foreach(var p in via.Append(new[]{b.Lon,b.Lat})){
        double x=Math.Sin((p[0]-lon)*d/2),y=Math.Sin((p[1]-lat)*d/2);
        result+=12742*Math.Asin(Math.Sqrt(y*y+Math.Cos(p[1]*d)*Math.Cos(lat*d)*x*x));lon=p[0];lat=p[1];
    }
    return result;
}
void Test(string src,string dst,bool verbose=false,double upper=33000,List<double[]> via=null){
    var a=ports[src];var b=ports[dst];
    var s=Stopwatch.StartNew();
    var (points,note)=planner.Plan(a,b,via);
    s.Stop();tested++;peak=Math.Max(peak,s.Elapsed.TotalMilliseconds);
    Require(points!=null,src+" → "+dst+" "+note);
    if(points==null)return;
    var km=Distance(a,b,points);
    if(src=="Mombasa"&&dst=="Catania" || src=="Port Said"&&dst=="Suez")Require(note.Contains("Suez Canal"),"Expected Suez transit");
    if(verbose)Console.WriteLine($"{src} → {dst} {km:0} km. {s.Elapsed.TotalMilliseconds:0.0} ms. {note}");
    Require(km>0 && km<=upper,src+" → "+dst+" excessive voyage "+km);
    Require(planner.Validate(a,b,points)=="",src+" → "+dst+" route failed validation");
    Require(planner.Validate(b,a,Enumerable.Reverse(points).ToList())=="",src+" → "+dst+" reverse course invalid");
    if(via!=null)foreach(var waypoint in via)Require(points.Any(p=>p.SequenceEqual(waypoint)),"Lost user waypoint");
}
foreach(var p in ports.Values.Where(c=>!c.Overseas&&!planner.NearCoast(c.Lon,c.Lat)))Console.WriteLine("Inland African terminal "+p.Name);
foreach(var c in new[]{("Malindi",40.10,-3.21),("Kilifi",39.85,-3.63),("Lamu",40.82,-2.23),("Badagry",2.88,6.41),("Safaga",33.93,26.74)}){
    Console.WriteLine($"{c.Item1} ocean access {planner.NearCoast(c.Item2,c.Item3,15)}, water {planner.IsWater(c.Item2,c.Item3)}");
    Require(planner.NearCoast(c.Item2,c.Item3,15),"Could not place shore site "+c.Item1);
    ports.Add(c.Item1,new City{Name=c.Item1,Lon=c.Item2,Lat=c.Item3,Port=true,Created=true});
}
foreach(var p in new[]{(36.82,-1.29),(32.72,-1.1),(12.2,25.2),(24.3,-30.0),(0.0,-20.0),(52.0,-23.0),(double.NaN,0.0)})Require(!planner.NearCoast(p.Item1,p.Item2),"False coastal site "+p);
Require(planner.Validate(ports["Mombasa"],ports["Lagos"],new())!="","Allowed overland course");
Require(planner.Plan(ports["Mombasa"],ports["Lagos"],new(){new[]{36.82,-1.29}}).Via==null,"Allowed inland waypoint");
Require(planner.Plan(ports["Mombasa"],ports["Mombasa"]).Via==null,"Allowed self loop");
Require(planner.Plan(ports["Mombasa"],new City{Lon=39.6,Lat=-4}).Via==null,"Allowed non-port endpoint");
Require(planner.Plan(ports["Mombasa"],new City{Port=true,Name="Nairobi",Lon=36.82,Lat=-1.29}).Via==null,"Allowed inland terminal");
Test("Malindi","Mombasa",true,220);
Test("Malindi","Mumbai",true,5200);
Test("Malindi","Rotterdam",true,14000);
// The baseline Mombasa–Catania route via Suez is about 7,707 km.
Test("Mombasa","Catania",true,8000);
Test("Port Said","Suez",true,240);
Test("Tunis","Dakar",true,5500);
Test("Malindi","Dar es Salaam",true,1000,new(){new[]{41.0,-5.4}});
Test("Cape Town","Lagos",true,6000);
Test("Badagry","Rotterdam",true,7900);
Test("Matadi","Walvis Bay",true,2900);
Test("Safaga","Guangzhou",true,12600);
Test("Lamu","Port Louis",true,3400);
Test("Kilifi","Singapore",true,9300);
foreach(var service in sim.Links.Where(l=>l.Mode=="Sea")) Test(service.A,service.B);
foreach(var dest in ports.Values.Where(c=>c.Overseas))Test("Malindi",dest.Name);
if(args.Contains("--all")){
   var existing=ports.Values.Where(c=>!c.Created).ToList();
   for(int i=0;i<existing.Count;i++)for(int j=i+1;j<existing.Count;j++)
       if(!existing[i].Overseas||!existing[j].Overseas)Test(existing[i].Name,existing[j].Name);
}
// A commissioned path must also survive the campaign's save/reload flow.
Campaign.CheckCoast=planner.NearCoast;
var live=Campaign.New(json,"Nairobi",2020,difficulty:"Sandbox");
live.Cash=1e9;
var offer=live.FoundPort("Creek Harbour","Kenya",40.10,-3.21,true);
Require(offer.Ok,"Site rejected "+offer.Message);
Require(!live.FoundPort("Ocean","Kenya",52,-23).Ok,"Open-ocean site accepted");
Require(!live.FoundPort("Inland","Kenya",36.925,-1.39).Ok,"Inland site accepted");
if(offer.Ok){
    var c=live.Cities[offer.Id];
    var port=live.Cities.Single(p=>p.Name=="Rotterdam");
    var passage=planner.Plan(c,port);
    Require(passage.Via!=null,passage.Message);
    var link=live.Build(c.Name,port.Name,"Sea",passage.Via,true);
    Require(link.Ok,"Could not commission service "+link.Message);
    if(link.Ok){
        var restored=Campaign.Load(live.Save());
        var route=restored.Links[link.Id];
        Require(route.Owned && Math.Abs(route.Km-Distance(c,port,passage.Via))<.001,"Commissioned route length differs");
        Require(planner.Validate(restored.Cities[offer.Id],port,route.Via)=="","Saved course changed");
        Require(route.Via.Count==passage.Via.Count && route.Via.Zip(passage.Via).All(p=>p.First.SequenceEqual(p.Second)),"Geometry lost after reload");
        Console.WriteLine("Port placement, sea service commissioning, distance and reload verified.");
    }
}
Console.WriteLine($"{tested} courses, {failed} failures, peak {peak:0.0} ms, total {watch.Elapsed.TotalSeconds:0.0}s.");
return failed==0?0:1;
