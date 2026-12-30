using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using AfricaSim;

internal static class TerminalChecks
{
    static void Require(bool condition, string why)
    {
        if (!condition) throw new Exception("Terminals: " + why);
    }

    static void CheckUpgrades(Campaign c)
    {
        var city = c.Cities.Single(x => x.Name == "Mombasa");
        Require(city.FacilityLevel("Port") == 1 && city.FacilityLevel("Warehouse") == 0,
            "Legacy port should be level 1 with no warehouse");
        Require(!c.Facility("Dubai", "Port", true).Ok && !c.Facility("Nairobi", "Port", true).Ok &&
            !c.Facility("Kisumu","Port",true).Ok && !c.Facility("Mombasa","Unknown",true).Ok,
            "Invalid port or facility accepted");
        double cash = c.Cash, assets = c.Assets;
        c.Cash = 0;
        Require(!c.Facility("Mombasa", "Port", true).Ok && c.Projects.Count == 0 && c.Assets == assets,
            "Unfunded upgrade accepted");
        c.Cash = cash;
        Quote Order(string type)
        {
            var q = c.Facility("Mombasa", type);
            Require(q.Ok && q.Days > 0 && q.Cost > 0 && q.Id == c.Cities.FindIndex(x=>x.Name=="Mombasa"), type+" quote");
            int level = city.FacilityLevel(type);
            var paid = c.Facility("Mombasa", type, true);
            cash -= q.Cost; assets += q.Cost;
            Require(paid.Ok && c.Cash == cash && c.Assets == assets &&
                !c.Facility("Mombasa", type, true).Ok && c.Cash == cash, type+" duplicate charge");
            var p = c.Projects.Single(x=>x.City==city.Name && x.Type==type);
            Require(p.TargetLevel == level + 1 && p.Days == q.Days, type+" pending");
            return q;
        }
        var port = Order("Port");
        var warehouse = Order("Warehouse");
        var factory = Order("Factory");
        if (!city.Station) Order("Station");
        if (!city.Airport) Order("Airport");
        Require(city.FacilityLevel("Port")==1 && !city.Warehouse && !city.Factory,"Early benefit");
        // Old in-progress construction records have no target level.
        var saved = c.Save().Replace(",\"TargetLevel\":1}", "}");
        c = Campaign.Load(saved);
        city = c.Cities.Single(x=>x.Name=="Mombasa");
        Require(c.Projects.Single(x=>x.Type=="Warehouse").TargetLevel==1, "Legacy project target");
        Require(c.Projects.Single(x=>x.Type=="Port").TargetLevel==2, "Pending upgrade after reload");
        c.Advance(port.Days-1);
        Require(city.FacilityLevel("Port")==1 && city.FacilityLevel("Warehouse")==1,"Port level changed too early");
        c.Advance(1);
        Require(city.FacilityLevel("Port")==2,"Port did not finish on time");
        c.Advance(c.Projects.Select(p=>p.Days).DefaultIfEmpty().Max());
        Require(c.Projects.Count==0 && city.Factory && city.Airport && city.Station, "Missing facilities");
        var types = new[]{"Station", "Port", "Warehouse", "Airport", "Factory"};
        for(int cycle=0;cycle<4;cycle++){
            cash=c.Cash; assets=c.Assets;
            foreach(var type in types)
                if(city.FacilityLevel(type)<City.MaxFacilityLevel) Order(type);
            c.Advance(c.Projects.Max(p=>p.Days));
        }
        c=Campaign.Load(c.Save());
        city=c.Cities.Single(x=>x.Name=="Mombasa");
        foreach(var type in types) Require(city.FacilityLevel(type)==5 && !c.Facility(city.Name,type,true).Ok,type+" cap");
        Require(c.Projects.Count==0,"Projects beyond level 5");
        Console.WriteLine("All five facilities reached level 5. Capital costs, deadlines, duplicate rejection, legacy projects and reload passed.");
    }

    static void CheckEffects(Campaign initial)
    {
        // Compare identical markets, prices and fleets at the same monthly auction.
        var c = initial;
        var low = c.Cities.Single(x=>x.Name=="Mombasa");
        low.Station=low.Warehouse=low.Factory=low.Airport=true;
        foreach(var m in low.Markets) m.Stock=100000;
        var upgraded = Campaign.Load(c.Save());
        var high = upgraded.Cities.Single(x=>x.Name=="Mombasa");
        high.StationUpgrades=high.WarehouseUpgrades=high.AirportUpgrades=high.PortUpgrades=high.FactoryUpgrades=1;
        c.Advance(31); upgraded.Advance(31);
        int n=0;
        foreach(string mode in new[]{"Rail","Sea","Road","Air"}){
            var l = c.Links.First(x=>x.Mode==mode && (x.A=="Mombasa"||x.B=="Mombasa") && x.Capacity>0);
            var h = upgraded.Links[l.Id];
            Require(h.Capacity>l.Capacity && h.TravelDays<=l.TravelDays && l.Departures==h.Departures,
                mode+" performance");
            Console.WriteLine($"{mode} capacity {l.Capacity:N1} -> {h.Capacity:N1} t per direction at {l.Departures} departures");
            n++;
        }
        Require(n==4,"Missing transport comparison");
        double raw=low.Markets.Sum(x=>x.Processed);
        Require(raw>0 && high.Markets.Sum(x=>x.Processed)>raw*1.349,"Processing limit");
        Require(high.Markets.Single(x=>x.Good=="Fruit").Stock > low.Markets.Single(x=>x.Good=="Fruit").Stock,
            "Cold storage");
    }

    static void CheckPort(Campaign c, SeaPlanner planner)
    {
        double cash = c.Cash;
        const string site = "Kilifi";
        const double x=39.85, y=-3.63;
        Quote At(string name, double lon, double lat, bool commit=true) => c.FoundPort(name, "Kenya", lon, lat, commit);
        Require(!At(site,36.82,-1.4).Ok && !At(site,33,-1).Ok && !At(site,48,-3).Ok &&
            !At("Mombasa",x,y).Ok && !At("New port",double.NaN,y).Ok && c.Cash==cash, "Invalid port");
        Campaign.CheckCoast = (_,_,radius) => radius==45;
        Require(!At(site,x,y).Ok && c.Facility("Garissa","Port").Ok,"Authoritative coastline callback");
        Campaign.CheckCoast = (lon,lat,radius) => !planner.IsWater(lon,lat) && planner.NearCoast(lon,lat,radius);
        // Establish two feeder markets before the new seaport.
        Require(c.Found("Inland depot","Kenya",39.11,-3.62,true).Ok,"Inland rail market");
        Require(c.Found("Local depot","Kenya",39.68,-3.59,true).Ok,"Local road market");
        var estimate=At(site,x,y,false);
        cash=c.Cash;
        var q=At(site,x,y);
        Require(estimate.Ok && estimate.Cost==q.Cost && q.Ok && q.Days==0 && c.Cash==cash-q.Cost,"Port founding");
        var p=c.Cities[q.Id];
        Require(p.Created && !p.PortAtStart && p.Port && !p.Station && p.Name==site && p.Markets.Count==24, "Trading post");
        Require(!At("kilifi",x+.05,y).Ok && !At("Duplicate",x,y).Ok, "Duplicate port");
        var rail=c.Build("Inland depot",site,"Rail", commit:true);
        var road=c.Build("Local depot",site,"Road", commit:true);
        var gateway=c.Cities.Single(x=>x.Name=="Dubai");
        var route=planner.Plan(p,gateway);
        Require(route.Via!=null && planner.Validate(p,gateway,route.Via)=="","Sea approach: "+route.Message);
        var sea=c.Build(site,"Dubai","Sea",route.Via,true);
        Console.WriteLine($"Planned Kilifi to Dubai {sea.Km:N1} km with {route.Via.Count} intermediate points.");
        Require(rail.Ok && road.Ok && sea.Ok,"Three-mode port construction");
        Require(c.StationDays(p)==rail.Days && !c.Facility(site,"Station",true).Ok,"Station charged twice");
        foreach(var l in new[]{rail,road,sea})c.SetRate(l.Id,.5);
        Require(c.Facility(site,"Warehouse",true).Ok && c.Facility(site,"Port",true).Ok,"Concurrent port works");
        c=Campaign.Load(c.Save());
        c.Advance(Math.Max(c.Projects.Max(v=>v.Days), Math.Max(rail.Days,sea.Days)));
        Require(c.Facility(site,"Warehouse",true).Ok && c.Facility(site,"Port",true).Ok,"Further upgrades");
        c.Advance(c.Projects.Max(v=>v.Days));
        c=Campaign.Load(c.Save()); p=c.Cities[q.Id];
        Require(p.Port && p.Rail && p.Station && c.StationDays(p)==0 && p.PortUpgrades==2 && p.WarehouseUpgrades==1, "Upgraded port reload");
        Require(c.Build("Voi",site,"Road").Ok && c.Build("Voi",site,"Rail").Ok,"Main network expansion");
        double landToSea=0, seaToLand=0, throughRail=0, throughRoad=0;
        int transfers=0;
        var tracked = new List<Shipment[]>();
        for (int month=0;month<12;month++)
        {
            // A distant shipment may reach this port several months after booking.
            // Check the transfer time only on bids made after commissioning.
            int firstBooking=c.NextId;
            c.Advance((c.Date.AddDays(1-c.Date.Day).AddMonths(1)-c.Date).Days);
            foreach(var order in c.Traffic.Where(s=>s.From==site || s.To==site).GroupBy(s=>s.Booking)){
                var legs=order.ToArray();
                if (order.Key<firstBooking) continue;
                if(legs.Length!=2 || legs[0].To!=site || legs[1].From!=site) continue;
                if(legs[0].LinkId!=sea.Id && legs[1].LinkId!=sea.Id) continue;
                var land=legs.First(t=>t.LinkId!=sea.Id);
                if(land.LinkId==rail.Id)throughRail+=land.Tonnes;
                if(land.LinkId==road.Id)throughRoad+=land.Tonnes;
                if(land.From==site)seaToLand+=land.Tonnes;else landToSea+=land.Tonnes;
                Require(legs[0].Tonnes==legs[1].Tonnes && legs[0].Good==legs[1].Good &&
                    legs[0].Start+legs[0].Duration==legs[1].Start,
                    $"Cross-dock schedule {c.DayIndex} {legs[0].Start}+{legs[0].Duration}->{legs[1].Start} {legs[0].From} to {legs[1].To}");
                tracked.Add(legs);
                transfers++;
            }
        }
        Console.WriteLine($"Kilifi through cargo: {transfers} transfers, {throughRail:N1} t by rail, {throughRoad:N1} t by road, {landToSea:N1} t outbound, {seaToLand:N1} t inbound.");
        Require(throughRail>0 && throughRoad>0 && landToSea>0 && seaToLand>0,"Missing intermodal flow");
        Require(c.Links.Skip(rail.Id).All(l=>l.Owned && l.ReadyDays==0 && l.Capacity>0),"Connections unavailable");
        int deadline=tracked.Max(legs=>legs[1].Start+legs[1].Duration);
        c.Advance(Math.Max(0,deadline-c.DayIndex)+60);
        Require(tracked.All(legs=>legs.All(s=>s.Paid && s.Revenue>0)),"Unpaid port movements");
        Console.WriteLine($"Paid arrivals verified for {tracked.Count*2} inland and ocean movements.");
    }

    static void CheckTrack(Campaign c)
    {
        var l=c.Links.Single(v=>v.Owned);
        int id=l.Id, beforeCount=c.Links.Count, oldBlocks=l.BlockCount;
        var bends=new List<double[]>{new[]{38.6,-.2},new[]{37.87,-.6}};
        var other=c.Links.First(x=>x.Mode=="Rail" && !x.Owned);
        Require(!c.Realign(other.Id,bends,true).Ok && !c.Realign(id,l.Via,true).Ok &&
            !c.Realign(id,new(){new[]{double.NaN,0}},true).Ok,"Rail ownership or edit check");
        Require(c.HoldBlock(id,1,true,true).Ok && !c.Realign(id,bends,true).Ok &&
            c.HoldBlock(id,1,false,true).Ok,"Signal protection");
        Require(c.Electrify(id,true).Ok && c.UpgradeSignals(id,true).Ok,"Retrofitting");
        string name=l.A+" to "+l.B;
        var oldKm=l.Km; var oldTransfer=l.TransferKm;
        var cash=c.Cash; var assets=c.Assets;
        var q=c.Realign(id,bends);
        Require(q.Ok&&q.Km>oldKm&&q.Cost>300000&&q.Days>0&&cash==c.Cash&&l.PendingVia==null,"Track preview: "+q.Message);
        c.Cash=q.Cost-1;
        Require(!c.Realign(id,bends,true).Ok && l.PendingVia==null,"Overspending");
        c.Cash=cash;
        var booked=c.Traffic.Where(t=>t.LinkId==id&&!t.Paid).ToArray();
        var schedules=booked.Select(t=>t.Path.Entry.ToArray()).ToArray();
        Require(booked.Length>0 && c.Realign(id,bends,true).Ok && !c.Realign(id,bends,true).Ok &&
            c.Assets==assets+q.Cost && c.Cash==cash-q.Cost && l.ReadyDays==q.Days,
            "Commit and duplicate rejection");
        Require(l.Km==oldKm && l.BlockCount==oldBlocks && booked.Select((t,i)=>t.Path.Entry.SequenceEqual(schedules[i])).All(x=>x),
            "Original traffic changed at commitment");
        bends[0][0]=0;
        l.LayoutControls=new(){new[]{38.6,-.2},new[]{37.87,-.6}};
        c=Campaign.Load(c.Save()); l=c.Links[id];
        Require(l.PendingVia[0][0]==38.6 && l.LayoutControls[0][0]==38.6 && c.Signals(id).Count==oldBlocks,"Plan reload");
        booked=c.Traffic.Where(t=>t.LinkId==id&&!t.Paid).ToArray();
        var original=l.Via;
        c.Advance(q.Days-1);
        Require(l.ReadyDays==1 && l.Via==original && booked.All(t=>t.Paid) && l.Capacity==0,"Train clearance");
        c.Advance(1);
        Require(l.PendingVia==null && l.Via!=original && l.OriginalVia==original && l.OriginalTransferKm==oldTransfer &&
            l.OriginalHistoricalRoute && !l.HistoricalRoute && l.TransferKm==0 && l.Km==q.Km && l.BlockCount!=oldBlocks &&
            l.Owned && l.Electrified && l.SignalLevel==2 && l.Realignments==1 && c.Signals(id).Count==l.BlockCount &&
            c.Links.Count==beforeCount,"Track switch");
        c.Advance(61);
        Require(l.Capacity>0 && l.Tonnes>0 && c.Signals(id).Count==l.BlockCount && !c.Realign(id,l.Via,true).Ok,
            "Reopening");
        var saved=c.Save();
        Require(Campaign.Load(saved).Save()==saved,"Realigned campaign reload");
        Console.WriteLine($"Track realignment on {name} passed. {booked.Length} booked trains cleared. {oldKm:N1} to {l.Km:N1} km, {oldBlocks} to {l.BlockCount} blocks, {l.Tonnes:N1} t booked after reopening.");
    }

    public static void Run(string world, string data)
    {
        Survey.Terrain=File.ReadAllBytes(Path.Combine(data,"terrain.bin"));
        using(var f=File.OpenRead(Path.Combine(data,"ground.bin"))) Survey.LoadGround(f);
        RouteArchive.Load(Path.Combine(data,"corridors.bin"));
        Campaign NewGame()=>Campaign.New(world,"Nairobi",2020,difficulty:"Sandbox");
        CheckTrack(NewGame());
        CheckUpgrades(NewGame());
        CheckEffects(NewGame());
        CheckPort(NewGame(),new SeaPlanner(world));
        Campaign.CheckCoast=null;
        Console.WriteLine("Terminal integration passed.");
    }
}
