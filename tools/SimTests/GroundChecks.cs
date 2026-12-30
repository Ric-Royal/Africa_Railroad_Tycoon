using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AfricaSim;

internal static class GroundChecks
{
    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new Exception("Terrain: " + reason);
    }

    private static void Near(double value, double expected, string reason, double tolerance = 1e-5)
        => Require(Math.Abs(value - expected) <= tolerance, $"{reason}: got {value}, expected {expected}");

    public static void Run(string world, string data)
    {
        // Values below are reference samples from the packaged little-endian
        // elevation grids, independent of the simulation's sampling code.
        Require(Survey.Ground == null, "Run before loading the high resolution grid");
        Survey.Terrain = File.ReadAllBytes(Path.Combine(data, "terrain.bin"));
        Require(Survey.Terrain.Length == 1141 * 961 * 3, "Regional grid size");
        var fallback = Survey.Sample(36.82, -1.29);
        Near(fallback.Z, 1702.92, "Regional elevation in Nairobi");
        Require(fallback.Land == 0 && Survey.Sample(33, -1).Land == 10 &&
                Survey.Sample(32.58, 15.58).River, "Regional land, lake and river flags");
        Near(Survey.SiteFactor(36.82, -1.29, "Station"), 1, "No detailed site premium in fallback mode");

        using (var stream = File.OpenRead(Path.Combine(data, "ground.bin"))) Survey.LoadGround(stream);
        Require(Survey.Ground.Length == 5701 * 4801 * 3, "Full grid size");
        var urban = Survey.Sample(36.82, -1.29);
        Near(urban.Z, 1672.2, "Interpolated detailed elevation in Nairobi");
        Near(urban.Slope, 1.1983882, "Slope in percent");
        Require(urban.Land == 8 && !urban.River, "Urban cover");
        var river = Survey.Sample(32.58, 15.58);
        Require(river.River && river.Land == 8, "River bit obscured urban cover in Khartoum");
        Near(river.Z, 382.96, "Khartoum elevation");
        Near(Survey.SiteFactor(32.58, 15.58, "Station"), 1 + .13 + .48 * .72 + .065 * .1844864,
            "Urban land, river and grading charges");
        var lake = Survey.Sample(33, -1);
        Require(lake.Z == 1134 && lake.Land == 10 && lake.Slope == 0, "Lake Victoria water surface");
        Near(Survey.SiteFactor(33, -1, "Port"), 1.1, "Port water treatment");
        Require(Survey.Sample(-30, 40).Land == 10 && Survey.Sample(65, -40).Land == 10 &&
                Survey.Sample(66, -40) == (0, 0, false, 0), "Grid edge handling");

        var survey = Campaign.New(world, "Nairobi", 2020, difficulty:"Sandbox");
        City At(string name) => survey.Cities.Single(c => c.Name == name);
        var nairobi = At("Nairobi");
        var mountain = Survey.For(nairobi, At("Garissa"), new() {new[] {37.3, -.15}}, "Rail");
        var direct = Survey.For(nairobi, At("Garissa"), null, "Rail");
        Require(mountain.High > 4400 && mountain.ForestKm > 60 && mountain.SteepKm > 100 &&
                mountain.Rise > 8000 && mountain.Factor > direct.Factor + .25 &&
                mountain.Profile.Count > direct.Profile.Count, "Mount Kenya waypoint did not affect the profile");
        var water = Survey.For(At("Kisumu"), At("Kampala"), null, "Rail");
        Require(water.Crossings >= 3 && water.WaterKm > 95 && water.WetKm > 15 &&
                water.BridgeCost > 1 && water.LandCost > 0, "Water, wetland and bridge charges");
        Near(water.Factor, 1 + water.BridgeCost + water.LandCost + water.SlopeCost, "Route premium components");
        var reverseWater = Survey.For(At("Kampala"), At("Kisumu"), null, "Rail");
        Require(water.Crossings == reverseWater.Crossings, "Endpoint crossing counts depend on direction");
        Near(reverseWater.WaterKm, water.WaterKm, "Water distance on return trip");
        Near(reverseWater.Factor, water.Factor, "Water and wetlands on return trip");
        foreach (string mode in new[] {"Air", "Sea"})
        {
            var free = Survey.For(At("Kisumu"), At("Kampala"), null, mode);
            Require(free.Factor == 1 && free.Profile.Count == 0, mode + " terrain exemption");
        }

        // A cross-border quote includes one additional station. Its cost and
        // border clearance days remain outside the rehabilitation discount.
        var moshi = At("Moshi");
        var crossing = Survey.For(nairobi, moshi, null, "Rail");
        var international = survey.Build("Nairobi", "Moshi", "Rail", reuse:true);
        var station = 700000 * Survey.SiteFactor(moshi.Lon, moshi.Lat, "Station");
        Require(international.Ok && !moshi.Station, "Cross-border quote");
        Near(international.Cost, Math.Round((1900000 + station + international.Km * 19400 * .64 * crossing.Factor) * 1.075),
            "Station premium and international capital surcharge");
        Near(international.Days, Math.Ceiling((25 + international.Km/2.9) * (1+.55*(crossing.Factor-1)) * .78 + 12),
            "Border clearance days");
        var air = survey.Build("Nairobi", "Kisumu", "Air", reuse:true);
        Require(air.Ok && air.Cost == Math.Round(2900000 + air.Km * 385) && air.Days == Math.Ceiling(12 + air.Km / 200),
            "Rehabilitation or grading incorrectly applied to flights");

        var built = Commission(survey, false);
        var reused = Commission(Campaign.New(world, "Nairobi", 2020, difficulty:"Sandbox"), true);
        Require(built.Cost > reused.Cost && built.Days > reused.Days, "Missing rail rehabilitation savings");
        Console.WriteLine($"Packaged terrain checks passed. Rail construction ${built.Cost:N0} / {built.Days} days. " +
                          $"Rehabilitation ${reused.Cost:N0} / {reused.Days} days.");
    }

    private static Quote Commission(Campaign c, bool reuse)
    {
        const string town = "Survey junction";
        double initial = c.Cash, assets = c.Assets;
        var work = c.Found(town, "Kenya", 37.25, -1.5, true);
        Require(work.Ok && work.Cost == Math.Round(950000 * (1 + .055 * .72 + 3.8881981 * .065)), "Trading post grading");
        double site = 1 + .055 * .72 + 3.8881981 * .12;
        Near(Survey.SiteFactor(37.25, -1.5, "Airport"), site, "Airport slope rate");
        var airport = c.Facility(town, "Airport", true);
        Require(airport.Ok && airport.Cost == Math.Round(4700000 * site) &&
                airport.Days == Math.Ceiling(70 * (1 + (site - 1) * .5)), "Terminal cost and deadline");
        var from = c.Cities.Single(city => city.Name == "Nairobi");
        var to = c.Cities.Last();
        var via = new List<double[]> { new[] {37.1, -1.39} };
        var rail = Survey.For(from, to, via, "Rail");
        Near(rail.Km, 53.73182055, "Survey distance");
        Require(rail.CityKm > 10 && rail.SteepKm > 13 && rail.Profile.Count == 53 && rail.LandCost > 0,
            "Endpoint and waypoint profile");
        var projects = new List<Quote>();
        foreach (var (mode, capital, unit, baseDays, speed, scale, share) in new[] {
            ("Rail", 1900000, 19400, 25, 2.9, 1.0, .64),
            ("Road", 350000, 4100, 9, 6.0, .71, .52),
            ("Pipe", 1850000, 14300, 20, 4.5, .54, 1.0) })
        {
            var terrain = Survey.For(from, to, via, mode);
            Near(terrain.Factor, 1 + (rail.Factor-1) * scale, mode + " terrain sensitivity");
            int count = c.Links.Count;
            var q = c.Build(from.Name, town, mode, via, reuse:reuse);
            Require(q.Ok && q.Id == count && c.Links.Count == count, mode + " preview");
            var reverse = c.Build(town, from.Name, mode, via, reuse:reuse);
            Require(reverse.Ok && reverse.Cost == q.Cost && reverse.Days == q.Days, mode + " quote depends on direction");
            bool rehab = reuse && mode != "Pipe";
            Near(q.Cost, Math.Round(capital + q.Km * unit * terrain.Factor * (rehab ? share : 1)), mode + " capital");
            Near(q.Days, Math.Ceiling((baseDays + q.Km / speed) * (1 + .55 * (terrain.Factor-1)) * (rehab ? .78 : 1)),
                mode + " commissioning days");
            var paid = c.Build(from.Name, town, mode, via, true, reuse);
            var l = c.Links.Last();
            Require(paid.Ok && l.PlayerBuilt && l.TracedRoute == rehab && l.CostBasis == q.Cost &&
                    paid.Cost == q.Cost && paid.Days == q.Days && l.ReadyDays == q.Days, mode + " commitment");
            projects.Add(q);
        }
        var bill = work.Cost + airport.Cost + projects.Sum(q => q.Cost);
        Require(c.Cash == initial - bill && c.Assets == assets + bill, "Capital charged or booked twice");
        c = Campaign.Load(c.Save());
        foreach (var q in projects.OrderBy(q => q.Days))
        {
            var line = c.Links[q.Id];
            Require(line.TracedRoute == (reuse && line.Mode != "Pipe"), "Rehabilitation provenance after reload");
            c.Advance(q.Days - c.DayIndex - 1);
            Require(line.ReadyDays == 1 && line.Capacity == 0 && c.Traffic.All(t=>t.LinkId!=line.Id),
                line.Mode + " active before completion");
            c.Advance(1);
            Require(line.ReadyDays == 0 && line.Status != "Building", line.Mode + " missed quoted opening");
        }
        Require(c.Cities.Last().Rail, "Railhead not commissioned");
        c.Advance(airport.Days - c.DayIndex - 1);
        Require(!c.Cities.Last().Airport, "Airport opened early");
        c.Advance(1);
        Require(c.Cities.Last().Airport && c.Projects.Count == 0, "Airport did not open");
        var link = c.Links[projects[0].Id];
        var upgrade = c.Upgrade(link.Id, true);
        double renewal = 1 + .45 * (rail.Factor - 1);
        Require(upgrade.Ok && upgrade.Cost == Math.Round(880000 * 1.2 + link.Km * 4500 * renewal) &&
                upgrade.Days == Math.Ceiling(23 * renewal), "Upgrade terrain allowance");
        c.Advance(upgrade.Days - 1);
        Require(link.Level == 1 && link.ReadyDays == 1, "Upgrade completed early");
        c.Advance(1);
        Require(link.Level == 2 && link.ReadyDays == 0, "Upgrade deadline");
        return projects[0];
    }
}
