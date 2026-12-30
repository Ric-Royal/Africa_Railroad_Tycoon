using System;
using System.Linq;

namespace AfricaSim;

public sealed partial class Campaign
{
    // The client has an ocean-connected shoreline map. The offline simulation
    // uses the regional mask when the client is absent (1 sea, 2 inland water).
    public static Func<double,double,double,bool> CheckCoast;

    private bool PortSite(double lon, double lat, double radius)
    {
        if (CheckCoast != null) return CheckCoast(lon, lat, radius);
        if (Survey.Terrain == null)
            return Cities.Any(c => c.Port && !c.Overseas && Distance(lon, lat, c.Lon, c.Lat) <= 80);
        int x = (int)Math.Round((lon + 30) * 12), y = (int)Math.Round((40 - lat) * 12);
        bool shore = false, land = false;
        // Include half a coarse cell diagonally to protect small coastal towns.
        for (int j = Math.Max(0, y - 7); j <= Math.Min(960, y + 7); j++)
        for (int i = Math.Max(0, x - 8); i <= Math.Min(1140, x + 8); i++)
        {
            var distance = Distance(lon, lat, i / 12.0 - 30, 40 - j / 12.0);
            int water = Survey.Terrain[(j * 1141 + i) * 3 + 2] & 3;
            if (water == 1 && distance <= radius + 6.6) shore = true;
            if (water == 0 && distance <= 12) land = true;
            if (shore && land) return true;
        }
        return false;
    }

    public Quote Found(string name, string country, double lon, double lat, bool commit = false) =>
        FoundSite(name, country, lon, lat, false, commit);

    public Quote FoundPort(string name, string country, double lon, double lat, bool commit = false) =>
        FoundSite(name, country, lon, lat, true, commit);

    private Quote FoundSite(string name, string country, double lon, double lat, bool port, bool commit)
    {
        name = name?.Trim() ?? "";
        if (name.Length < 2 || name.Length > 48 || Cities.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return No("Choose a unique site name of 2 to 48 characters.");
        if (!double.IsFinite(lon + lat) || Math.Abs(lon) > 180 || Math.Abs(lat) > 90)
            return No("Choose a site in an African country.");
        var near = Cities.Where(c => c.Country == country && !c.Overseas).MinBy(c => Distance(lon, lat, c.Lon, c.Lat));
        if (near == null) return No("Choose a site in an African country.");
        if (Cities.Any(c => Distance(lon, lat, c.Lon, c.Lat) < 1))
            return No("Choose a site at least 1 km from another market.");
        if (port && !PortSite(lon, lat, 15)) return No("Choose a site on the ocean coast.");
        double site = Survey.SiteFactor(lon, lat, port ? "Port" : "Station");
        string note = port ? "Open a level 1 port. Connect sea and land services here." : $"Open a trading post near {near.Name}.";
        Quote q = Offer((port ? 8700000 : 950000) * site, $"{note} Site works add {site-1:P1}.", 0, Cities.Count);
        if (commit && q.Ok)
        {
            Cash -= q.Cost; Assets += q.Cost;
            var c = new City { Name = name, Country = country, Lon = lon, Lat = lat, Station = !port, Port = port,
                Created = true, Population = 12000, PopulationStart = 12000, Goods = near.Goods.Take(1).ToList() };
            string local = port ? "Fish" : "Grain";
            if (!c.Goods.Contains(local)) c.Goods.Add(local);
            Cities.Add(c); _index[name] = Cities.Count - 1; InitializeMarkets(c);
            Preview();
            if (port) Report("Seaport opened", $"Build a shipping route and an inland connection at {name} to attract through freight.");
            else Report("New trading post", $"{name} is ready for track, road or terminal construction.");
        }
        return q;
    }

    // A funded station can serve more than one line. A later line waits for
    // the original opening instead of charging for duplicate station works.
    public int StationDays(City c)
    {
        if (c == null || c.Station) return 0;
        var p = Projects.Find(p => p.City == c.Name && p.Type == "Station");
        if (p != null) return p.Days;
        int days = 0;
        foreach (var l in Links)
            if (l.Mode == "Rail" && l.Owned && l.ReadyDays > 0 && l.PendingLevel == 0 &&
                (l.A == c.Name || l.B == c.Name) && (days == 0 || days > l.ReadyDays)) days = l.ReadyDays;
        return days;
    }

    public Quote Facility(string city, string type, bool commit = false)
    {
        if (city == null || !_index.TryGetValue(city, out int index) || Cities[index].Overseas) return No("Select an African town.");
        var c = Cities[index];
        var pending = Projects.Find(p => p.City == city && p.Type == type);
        if (pending != null) return No($"{type} works have {pending.Days} days left.");
        int current = c.FacilityLevel(type);
        if (current >= City.MaxFacilityLevel) return No("Already at the maximum level.");
        if (type == "Port" && current == 0 && !PortSite(c.Lon, c.Lat, 45)) return No("A seaport needs an ocean coast.");
        if (type == "Station" && current == 0 && StationDays(c) > 0) return No($"Station included in rail works, {StationDays(c)} days left.");
        var (basis, days, effect) = type switch {
            "Station" => (975000, 20, "Add 8% of base rail capacity and speed up handling."),
            "Port" => (8700000, 120, current == 0 ? "Connect to shipping routes." :
                       current == 2 ? "Add 15% of base sea capacity. A level 2 warehouse enables same-day transfers." :
                       "Add 15% of base sea capacity and speed up handling."),
            "Airport" => (4700000, 70, current == 0 ? "Open cargo flights." : "Add 12% of base air capacity and speed up handling."),
            "Warehouse" => (790000, 18, "Add 8% of base capacity on all modes, store more and reduce spoilage."),
            "Factory" => (2850000, 75, current == 0 ? "Process local goods and create jobs." : "Add 35% of base processing capacity when supplies allow."),
            _ => (0, 0, "")
        };
        if (basis == 0) return No("Unknown facility.");
        double site = Survey.SiteFactor(c.Lon, c.Lat, type);
        double cost = basis * site * (current == 0 ? 1 : .35 + .23 * current);
        double time = days * (1 + (site - 1) * .5) * (current == 0 ? 1 : .32 + .17 * current);
        string works = site > 1 ? $" Site premium {site-1:P1}." : "";
        Quote q = Offer(cost, $"Level {current+1}. {effect}{works}", (int)Math.Ceiling(time), index);
        if (q.Ok && commit)
        {
            Cash -= q.Cost; Assets += q.Cost;
            Projects.Add(new Project { Type = type, City = city, Days = q.Days, TargetLevel = current + 1 });
            Preview();
        }
        return q;
    }

    private void CompleteFacility(Project p)
    {
        City c = Cities[_index[p.City]];
        int upgrade = Math.Clamp(p.TargetLevel, 1, City.MaxFacilityLevel) - 1;
        switch (p.Type)
        {
            case "Airport": c.Airport = c.AddedAirport = true; c.AirportUpgrades = upgrade; break;
            case "Port": c.Port = true; c.PortUpgrades = upgrade; break;
            case "Station": c.Station = c.AddedStation = true; c.StationUpgrades = upgrade; break;
            case "Warehouse": c.Warehouse = true; c.WarehouseUpgrades = upgrade; break;
            case "Factory": if (!c.Factory) OpenFactory(c); c.FactoryUpgrades = upgrade; break;
        }
        Report(p.Type + (upgrade > 0 ? " upgraded" : " open"),
            $"{c.Name} has a level {upgrade + 1} {p.Type.ToLowerInvariant()}. New capacity applies at the next monthly freight auction.");
    }
}
