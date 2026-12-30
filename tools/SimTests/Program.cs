using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using AfricaSim;

static void Check(bool truth, string message)
{
    if (!truth) throw new Exception(message);
}

var world = File.ReadAllText(args.Length > 0 ? args[0] : "game/data/world.json");
if (args.Contains("terminals"))
{
    TerminalChecks.Run(world, Path.GetDirectoryName(Path.GetFullPath(args[0])));
    return;
}
if (args.Contains("mapped"))
{
    // This independent run uses the same process-wide archive as the game.
    MappedChecks.Run(world, Path.GetDirectoryName(Path.GetFullPath(args[0])), args.Contains("quick"));
    return;
}
var sim = Campaign.New(world, "Nairobi", 2020);
var firstCityCount = sim.Cities.Count;
Console.WriteLine($"{sim.Cities.Count} cities, {sim.Links.Count} routes, {sim.Shipments.Count} active shipments, {sim.Traffic.Count} journeys, {sim.Save().Length} chars, {sim.Profit:N0} profit.");
foreach(var l in sim.Links.Where(l=>l.A=="Nairobi" || l.B=="Nairobi"))
    Console.WriteLine($"{l.A} {l.B} {l.Mode} {l.Tonnes:N0} / {2*l.Capacity:N0} tonnes {l.Profit:N0} profit {l.Owned}");
foreach(var m in sim.Links.GroupBy(l=>l.Mode))
    Console.WriteLine($"{m.Key}: {m.Count(l=>l.Tonnes>0)}/{m.Count()} active {m.Count(l=>l.Profit>0)} profitable, {m.Sum(l=>l.Tonnes):N0} t, {m.Sum(l=>l.Profit):N0} profit");
Check(sim.Save()==Campaign.Load(sim.Save()).Save(), "Initial save failed");
if(args.Contains("signals")) SignalChecks.Run(sim);
if(args.Contains("contracts"))
{
    string baseline = sim.Save();
    var legacy = System.Text.Json.Nodes.JsonNode.Parse(baseline).AsObject();
    foreach(string field in new[]{"ActiveContract","ContractsWon","ContractsLost"}) legacy.Remove(field);
    Check(Campaign.Load(legacy.ToJsonString()).Save()==baseline,"Pre-contract save compatibility");
    var offers = sim.Offers.ToArray();
    Check(offers.Length>1 && sim.Save()==baseline, "Viewing contracts mutated game");
    var successes=0;
    var control=Campaign.Load(baseline);
    control.Advance(90);
    foreach(var job in offers)
    {
        var testContract=Campaign.Load(baseline);
        Check(testContract.AcceptContract(job.Id).Ok && testContract.Save()==baseline, "Contract preview");
        Check(testContract.AcceptContract(job.Id,true).Ok && !testContract.AcceptContract(job.Id,true).Ok,"Sign only once");
        Check(testContract.Cash==sim.Cash-job.Deposit && testContract.Offers.Count==0,"Escrow and exclusivity");
        testContract.Advance(15);
        var restored=Campaign.Load(testContract.Save());
        testContract.Advance(75);
        restored.Advance(75);
        Check(testContract.Save()==restored.Save(), "Active contract save and restore");
        Check(testContract.ActiveContract==null && testContract.ContractsWon+testContract.ContractsLost==1,"Deadline");
        Check(testContract.Tonnes==control.Tonnes && testContract.State==control.State && testContract.LifetimeTonnes==control.LifetimeTonnes,"No phantom cargo");
        double adjustment=testContract.ContractsWon==1 ? job.Reward : -job.Deposit-job.Fine;
        Check(Math.Abs(testContract.Cash-control.Cash-adjustment)<.01,"Payout mismatch");
        successes+=testContract.ContractsWon;
        Console.WriteLine($"Contract {job.Customer} via {job.From} to {job.To}, {job.Good} {job.Tonnes}t {adjustment:+0;-0}");
    }
    Check(successes>0, "No winnable real offer");
    var lost=Campaign.Load(baseline);
    var penalty=offers.First(j=>j.Deposit>0);
    Check(lost.AcceptContract(penalty.Id,true).Ok,"Sign loss case");
    lost.SetActive(penalty.LinkId,false);
    lost.Advance(90);
    Check(lost.ContractsLost==1 && lost.ActiveContract==null,"Suspending fails the target");
    Console.WriteLine($"Contract accounting passed. {successes}/{offers.Length} won by unchanged service");
}
Check(sim.OwnedCount == 1 && sim.Shipments.Count > 0, "No initial operating line");
Check(!sim.Loan(double.NaN, true).Ok && !sim.Loan(-100, true).Ok, "Loan validation");
Check(sim.Loan(2000000, true).Ok && sim.Loan(-2000000, true).Ok && sim.Debt == 0, "Loan repayment");
Check(sim.Pact("Kenya", true).Ok && !sim.Pact("Kenya", true).Ok && sim.SetInsurance(true,true).Ok, "Policy");
Check(sim.Found("Newtown","Kenya",37.25,-1.5,true).Ok && !sim.Found("Newtown","Kenya",37.25,-1.5,true).Ok, "New station");
Check(sim.Build("Nairobi","Newtown","Rail",new(){new[]{37.1,-1.39}}, true).Ok,"Build");
Check(!sim.Build("Newtown","Nairobi","Rail",commit:true).Ok, "Duplicate");
Check(!sim.Build("Nairobi","Newtown","Sea",commit:true).Ok, "Nonport");
Check(sim.Facility("Newtown","Factory",true).Ok,"Factory");
var test = sim.Links.Last();
sim.Advance(88);
Check(sim.Cities.Last().Factory && sim.Cities.Last().Rail && test.ReadyDays==0,"Completion");
Check(sim.Electrify(test.Id,true).Ok && sim.BuyUnit(test.Id,true).Ok && sim.Upgrade(test.Id,true).Ok,"Fleet");
sim.SetService(test.Id,9999,false);
Check(test.Departures == test.MaxDepartures,"Schedule");
sim.SetRate(test.Id,1.55);
sim.Advance(50);
Check(test.Level==2 && test.Condition <100 && sim.Maintain(test.Id,true).Ok,"Upgrades and maintenance");
Check(sim.Cities.All(c=>c.Markets.All(m=>m.Stock>=0&&m.Incoming>=0&&double.IsFinite(m.Price))),"Stock");
Check(sim.Links.All(l=>l.ReservedA<=l.Capacity+.01&&l.ReservedB<=l.Capacity+.01),"Capacity");
var res = Campaign.Load(sim.Save());
res.Advance(240);
for(int i=0;i<240;i++){sim.Advance(1); _=sim.Shipments.Count;}
Check(sim.Save()==res.Save() && sim.AfCfta,"Cross-speed replay");
Check(sim.Cities.Sum(c=>c.NetMigration)==0,"Population migration imbalance");
Check(sim.Traffic.Where(s=>sim.Links[s.LinkId].Mode=="Pipe").All(s=>s.Good is "Oil" or "Fuel" or "Gas"),"Nonfluid pipeline");
Check(sim.Links.All(l=>l.Tonnes<=2*l.Capacity+.01),"Overbooking");
Console.WriteLine("Campaign command checks passed");
if(args.Contains("modes"))
{
    var secondary=Campaign.New(world,"Praia",2020,difficulty:"Sandbox",historicalAfCfta:false);
    Check(secondary.Home=="Praia"&&secondary.OwnedCount==1,"Island start");
    foreach(var mode in new[]{"Air","Rail","Road","Sea","Pipe"})
    {
        var candidate = secondary.Links.First(l=>l.Mode==mode&&!l.Owned&&l.ReadyDays==0);
        Check(secondary.Acquire(candidate.Id,true).Ok && !secondary.Acquire(candidate.Id,true).Ok,mode+" acquire");
        var pair=(from a in secondary.Cities from b in secondary.Cities where a.Name!=b.Name && a.Port && b.Port && a.Airport && b.Airport && !a.Overseas && !b.Overseas && secondary.Build(a.Name,b.Name,mode).Ok select (a.Name,b.Name)).First();
        Check(secondary.Build(pair.Item1,pair.Item2,mode,commit:true).Ok,mode+" build");
    }
    secondary.Advance(60);
    Check(secondary.Incidents.Any(i=>i.Kind=="Health"),"2020 health event");
    secondary.Advance(380);
    Check(!secondary.AfCfta && secondary.Incidents.Any(i=>i.Kind=="Suez"),"Policy scenario");
    Check(secondary.Cities.Count==firstCityCount&&secondary.OwnedCount==11,"All modes");
    var hard=Campaign.New(world,"Lusaka",2021,difficulty:"Hard");
    hard.Cash=-100000000;
    hard.Advance(150);
    Check(hard.Ended&&hard.DaysInRed==90&&hard.DayIndex==90,"Insolvency");
    Console.WriteLine("All five modes, island start, landlocked start, insolvency and shock checks passed");
    var counter=Campaign.New(world,"Praia",2020,difficulty:"Sandbox",historicalAfCfta:true);
    counter.Advance(440);
    for(int i=0;i<48;i++)
    {
        counter.Advance(31);
        secondary.Advance(31);
        Check(counter.Incidents.Select(e=>(e.Title,e.Until)).SequenceEqual(secondary.Incidents.Select(e=>(e.Title,e.Until))),"Inconsistent exogenous events");
    }
    Check(counter.AfricanTrade!=secondary.AfricanTrade,"Independent economic choices");
    Console.WriteLine("Policy scenario event parity passed");
}
if (args.Contains("starts"))
{
    int starts=0;
    foreach (var city in sim.Cities.Where(c=>!c.Overseas&&!c.Created))
    {
        var opening=Campaign.New(world,city.Name,2020);
        var concession=opening.Links.SingleOrDefault(l=>l.Owned);
        Check(concession!=null && opening.Home==city.Name && (concession.A==city.Name||concession.B==city.Name),city.Name+" lacks a service");
        if(concession.Profit<0)Console.WriteLine($"LOSS {city.Name} {concession.Profit:N0}");
        opening.Advance(32);
        Check(!opening.Ended && double.IsFinite(opening.Cash),city.Name+" first month failed");
        starts++;
    }
    Console.WriteLine($"First months passed for {starts} starting locations in {sim.Cities.Where(c=>!c.Overseas&&!c.Created).Select(c=>c.Country).Distinct().Count()} countries and territories");
    var coast=Campaign.New(world,"Accra",2020,difficulty:"Sandbox");
    Check(coast.Found("Winneba Harbour","Ghana",-.624,5.35,true).Ok,"New coastal terminal");
    Check(coast.Facility("Winneba Harbour","Port",true).Ok,"New port");
    var quay=coast.Cities.Last();
    var destination=coast.Cities.First(c=>c.Country=="Ghana" && c.Port);
    Check(!coast.Build(quay.Name,destination.Name,"Sea").Ok,"Premature launch");
    coast.Advance(120);
    Check(quay.Port && coast.Build(quay.Name,destination.Name,"Sea",commit:true).Ok,"Port missing after construction");
    Check(coast.Build(quay.Name,"Accra","Rail",commit:true).Ok,"New port railhead");
    coast.Advance(210);
    Check(coast.Links.TakeLast(2).All(l=>l.ReadyDays==0&&l.Owned)&&quay.Rail,"New port services");
    Console.WriteLine("Coastal station, new seaport, shipping and rail connection passed");
}
if(args.Contains("full"))
{
    var sw=Stopwatch.StartNew();
    var run=args.Contains("sandbox")?Campaign.New(world,"Dakar",411,difficulty:"Sandbox",historicalAfCfta:false):Campaign.New(world,"Nairobi",2020);
    for(int y=2020;y<2220;y++)
    {
        run.Advance(DateTime.IsLeapYear(y)?366:365);
        Check(run.Cities.All(c=>c.Markets.All(m=>double.IsFinite(m.Price+m.Stock+m.Demand)&&m.Stock>=0&&m.Incoming>=0)),"Market "+y);
        Check(run.Cities.Sum(c=>c.NetMigration)==0,"Migration "+y);
        Check(run.Date.Year==y+1 && run.History.Count==y-2019,"Year "+y);
        if(y==2119)run=Campaign.Load(run.Save());
        if ((y+1)%20==0)Console.WriteLine($"{y+1} Cash={run.Cash:N0} Trade={run.WorldTrade:N0} t Population={run.Cities.Sum(c=>c.Population):N0} {sw.Elapsed.TotalSeconds:N2}s");
    }
    Check(run.Ended && run.Goals.Last().Done && double.IsFinite(run.Cash),"Final");
}

// The packaged terrain is process-global and loaded only for this final scenario.
if(args.Contains("ground")) GroundChecks.Run(world, Path.GetDirectoryName(Path.GetFullPath(args[0])));
