using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AfricaSim;

internal static class MappedChecks
{
    static void Require(bool ok, string reason)
    {
        if (!ok) throw new Exception("Mapped campaign: " + reason);
    }

    // Independent spherical distance using the angle between unit vectors.
    static double Km(double x, double y, double lon, double lat)
    {
        double a = y * Math.PI/180, b = lat * Math.PI/180, d = (lon-x) * Math.PI/180;
        double east = Math.Cos(b)*Math.Sin(d);
        double north = Math.Cos(a)*Math.Sin(b) - Math.Sin(a)*Math.Cos(b)*Math.Cos(d);
        double dot = Math.Sin(a)*Math.Sin(b) + Math.Cos(a)*Math.Cos(b)*Math.Cos(d);
        return 6371 * Math.Atan2(Math.Sqrt(east*east + north*north), dot);
    }

    static void CheckArchive(string world, string source)
    {
        int expected = RouteArchive.Lines.Count;
        Require(expected > 0, "No historical alignments loaded from " + source);
        Require(new FileInfo(source).Length == 8L + RouteArchive.Lines.Values.Sum(v => 16L + 8L * v.Points.Count),
            "Unexpected ABR1 record size");
        var c = Campaign.New(world, "Nairobi", 2020, difficulty:"Sandbox");
        Require(c.Links.Count(l => l.HistoricalRoute) == expected, "Archive entries did not attach to game links");
        // Extra funds allow checking independent purchase and renewal quotes
        // for the whole archive in one disposable scenario.
        c.Cash = 1e11;
        int open = 0, rails = 0;
        double total = 0;
        foreach (var (id, record) in RouteArchive.Lines)
        {
            var l = c.Links[id];
            var a = c.Cities[l.EndA];
            var b = c.Cities[l.EndB];
            string label = $"{id} {l.A} to {l.B} by {l.Mode}";
            bool rail = l.Mode == "Rail";
            if (rail) rails++;
            Require(l.HistoricalRoute && !l.PlayerBuilt && (rail || l.Mode=="Road") &&
                l.Via.Count == record.Points.Count && l.Via.Count > 0, label + " geometry");
            double x = a.Lon, y = a.Lat, length = 0;
            for (int i=0; i<l.Via.Count; ++i)
            {
                var p = record.Points[i];
                Require(p.Length==2 && Math.Abs(p[0])<=180 && Math.Abs(p[1])<=90 && l.Via[i].SequenceEqual(p),
                    label + " invalid archived vertex");
                length += Km(x,y,p[0],p[1]);
                if (i==0) Require(Math.Abs(length-record.AccessA)<.01, label + " terminal A mismatch");
                x = p[0]; y = p[1];
            }
            double last = Km(x,y,b.Lon,b.Lat);
            length += last;
            Require(Math.Abs(last-record.AccessB)<.01 && Math.Abs(l.TransferKm-record.AccessA-record.AccessB)<.00001,
                label + " terminal B mismatch");
            Require(Math.Abs(length-l.Km)<.00001 && l.Km>0, label + " incorrect operating distance");
            total += l.Km;
            var survey = Survey.For(a,b,l.Via,l.Mode);
            Require(survey.Profile.Count>l.Via.Count && survey.Factor>=1 && double.IsFinite(survey.Factor),
                label + " missing survey");
            if (l.ReadyDays > 0) continue;
            open++;
            if (l.Capacity>0)
            {
                double expectedFare = (rail ? 5 + length*.043 : 7 + length*.099)*l.Rate;
                Require(Math.Abs(l.Fare-expectedFare)<.00001 && l.TravelDays>=1 &&
                    double.IsFinite(l.TravelDays+l.Costs+l.Profit), label + " distance-based freight quote");
            }
            if (!l.Owned) Require(c.Acquire(id,true).Ok, label + " concession purchase");
            double factor = 1 + .45*(survey.Factor-1);
            var q = c.Upgrade(id);
            double cost = Math.Round((rail ? 880000 : 185000)*1.2 + length*(rail ? 4500 : 650)*factor);
            Require(q.Ok && q.Cost==cost && q.Days==Math.Ceiling(23*factor), label + " upgrade estimate");
        }
        Require(rails>0 && rails<expected && open>0, "Both road and rail alignments required");
        Console.WriteLine($"Archive geometry passed for {rails} rail and {expected-rails} road alignments, " +
            $"{total:N1} km, {open} renewal quotes. {c.Links.Count(l=>l.Mode is "Rail" or "Road")-expected} scenario alignments retained.");
    }

    static void CheckStarts(string world, Campaign reference, Stopwatch timer)
    {
        var locations = reference.Cities.Where(c=>!c.Overseas && !c.Created).ToList();
        Require(locations.Count==252,"Expected 252 selectable markets");
        int count=0, losses=0;
        foreach (var home in locations)
        {
            var c = Campaign.New(world,home.Name,2020);
            var line = c.Links.Single(l=>l.Owned);
            Require(c.Home==home.Name && (line.A==home.Name || line.B==home.Name) &&
                    line.ReadyDays==0 && c.Links.Count(l=>l.HistoricalRoute)==RouteArchive.Lines.Count,
                home.Name + " starting service");
            if (line.Profit < 0) losses++;
            c.Advance(60);
            Require(!c.Ended && c.Date==new DateTime(2020,3,1) && c.FiscalMonths==2 &&
                    double.IsFinite(c.Cash+c.Equity+c.Profit) && c.Cities.Sum(city=>city.NetMigration)==0,
                home.Name + " opening months");
            if (++count%50==0) Console.WriteLine($"Checked {count}/{locations.Count} starts in {timer.Elapsed.TotalSeconds:N1}s.");
        }
        Console.WriteLine($"All {count} mapped campaign openings passed two months. {losses} had an initial operating loss.");
    }

    public static void Run(string world, string data, bool quick)
    {
        var timer = Stopwatch.StartNew();
        string source=Path.Combine(data,"corridors.bin");
        RouteArchive.Load(source);
        GroundChecks.Run(world,data);
        CheckArchive(world,source);
        var run=Campaign.New(world,"Nairobi",2020);
        var line=run.Links.Single(l=>l.Owned);
        Require(line.Mode=="Rail" && line.HistoricalRoute,"Opening service must use an archived railway");
        int lineId=line.Id;
        Console.WriteLine($"Testing shared blocks on {line.A} to {line.B}, {line.Km:N2} km, {line.BlockCount} sections.");
        SignalChecks.Run(run);
        CheckStarts(world,run,timer);
        int end=quick ? 2022 : 2220, restore=quick ? 2021 : 2120;
        int busyYears=0;
        for(int year=2020;year<end;year++)
        {
            run.Advance(DateTime.IsLeapYear(year)?366:365);
            int now=year+1;
            Require(run.Date==new DateTime(now,1,1) && run.History.Count==now-2020 &&
                    run.Ended==(now==2220) && double.IsFinite(run.Cash+run.Equity+run.WorldTrade), "Campaign year "+now);
            Require(run.Cities.Sum(c=>c.NetMigration)==0 &&
                    run.Cities.All(c=>c.Markets.All(m=>m.Stock>=0 && m.Incoming>=0 && double.IsFinite(m.Price+m.Stock+m.Demand))),
                "Market consistency "+now);
            if (now==restore)
            {
                string saved=run.Save();
                // A save must retain the player's original map and timetable,
                // even if a different archive is installed when it is loaded.
                RouteArchive.Lines.Clear();
                run=Campaign.Load(saved);
                Require(saved==run.Save(),"Save changed at "+now);
                RouteArchive.Load(source);
                Console.WriteLine($"Reloaded {now} with saved geometry and schedules intact.");
            }
            var active=run.Links[lineId];
            Require(active.Owned && active.HistoricalRoute && active.Km==line.Km && active.BlockCount==line.BlockCount &&
                    active.Via.Count==line.Via.Count && run.Signals(lineId).Count==active.BlockCount, "Railway changed in "+now);
            if (run.Traffic.Any(t=>t.LinkId==lineId && t.Path!=null)) busyYears++;
            SignalChecks.Timetable(run);
            if (now%20==0 || now==end)
                Console.WriteLine($"{now} cash ${run.Cash:N0}, {run.WorldTrade:N0} t trade, {timer.Elapsed.TotalSeconds:N1}s.");
        }
        Require(busyYears>0 && run.LifetimeTonnes>0 && (quick || run.Goals.Last().Done), "No sustained rail service or campaign completion");
        Console.WriteLine($"Mapped integration passed through January {end}. Trains booked at {busyYears}/{end-2020} annual checks.");
    }
}
