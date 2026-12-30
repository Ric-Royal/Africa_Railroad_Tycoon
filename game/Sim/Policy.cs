using System;
using System.Collections.Generic;
using System.Linq;

namespace AfricaSim;

public sealed partial class Campaign
{
    private static readonly HashSet<string> Eac = new() { "Burundi", "Tanzania", "Uganda", "Kenya", "Rwanda", "South Sudan" };
    private static readonly HashSet<string> Sacu = new() { "South Africa", "Botswana", "Eswatini", "Lesotho", "Namibia" };

    private double Duty(City source, City buyer, int commodity)
    {
        string a = source.Country, b = buyer.Country;
        if (a == b || Eac.Contains(a) && Eac.Contains(b) || Sacu.Contains(a) && Sacu.Contains(b)) return 0;
        if (source.Overseas && buyer.Overseas) return .10;
        double standard = commodity is 0 or 2 or 4 ? .035 : commodity is 14 or 15 or 16 ? .16 : .085;
        if (!AfCfta || source.Overseas || buyer.Overseas || a == "Eritrea" || b == "Eritrea") return standard;
        // Origin is the producer, never a transshipment depot. Regions and
        // products adopt schedules at different speeds in this scenario.
        int lag = commodity switch {
            0 or 16 => 5, // sensitive foods and vehicles
            3 or 4 or 5 or 9 => 3,
            10 or 11 or 13 or 15 or 19 or 22 or 23 => 1,
            _ => 2
        };
        double reduction = Math.Clamp((Date.Year - 2020 - lag) / 7.0, 0, 1);
        return standard * (1 - reduction * (commodity is 0 or 16 ? .36 : .96));
    }

    private void Shock(string title, string text, string country, string kind, int months, double severity)
    {
        Incidents.Add(new Incident { Title = title, Text = text, Country = country, Kind = kind,
            Until = Date.AddMonths(months), Severity = severity });
        Report(title, text + $" Through {Date.AddMonths(months).AddDays(-1):MMM yyyy}.");
    }

    private void Events()
    {
        Incidents.RemoveAll(e => Date >= e.Until);
        foreach (string k in Pacts.Where(p => Date >= p.Value).Select(p => p.Key).ToArray())
        {
            Pacts.Remove(k);
            Report("Freight accord expired", k + " returns to standard clearance procedures.");
        }
        double transition = Transition(Date.Year);
        if (Date.Year == 2020 && Date.Month == 3)
            Shock("Pandemic inspections", "Border checks, labour shortages and reduced flight schedules slow transport.", "Global", "Health", 10, .28);
        if (Date.Year == 2021 && Date.Month == 1 && HistoricalAfCfta)
        {
            AfCfta = true;
            Report("AfCFTA trading begins", "Origin-based preferences now phase in across eligible African markets. Existing customs unions keep their rates. Scenario tariff schedules are estimates.");
        }
        if (Date.Year == 2021 && Date.Month == 3)
            Shock("Suez backlog", "Suez delays are disrupting Mediterranean and East African maritime connections.", "Egypt", "Suez", 1, .4);
        if (Date.Year == 2022 && Date.Month == 3)
            Shock("Black Sea disruption", "Higher energy costs from the war in Ukraine affect freight worldwide.", "Global", "Oil", 9, .38);
        if (Date.Year == 2023 && Date.Month == 12)
            Shock("Red Sea diversions", "Risk in the Red Sea increases voyage times and sea freight costs.", "Red Sea", "Suez", 11, .45);
        // Exogenous shocks have a private month-specific stream. A different
        // tariff policy or more consignments must not reroll a future drought.
        long scenario = ((long)(uint)Seed * 65537 + (long)FiscalMonths * 130363 + 71) % 2147483646L + 1;
        double Draw()
        {
            scenario = scenario * 48271L % 2147483647;
            return scenario / 2147483647.0;
        }
        Draw();
        if (Date.Year >= 2021 && Draw() < .48)
        {
            int originalCount = Cities.Count(c => !c.Created);
            var pick = Draw() < .18 ? Cities[_index[Home]] : Cities[(int)(Draw() * originalCount)];
            string nation = pick.Country;
            if (!Incidents.Any(i => i.Country == nation))
            {
                double r = Draw();
                int months = 2 + (int)(Draw() * 5);
                if (r < .16 + .06 * transition)
                    Shock($"Poor harvest · {nation}", "A dry season cuts farm supply. Importers seek alternative markets.", nation, "Drought", months, .46);
                else if (r < .33)
                    Shock($"Floods · {nation}", "Damaged track and roads reduce overland capacity. Alternative connections gain traffic.", nation, "Flood", months, .51);
                else if (r < .46)
                    Shock($"Border dispute · {nation}", "Cross-border road and rail bookings suspended. Sea and air gates remain available.", nation, "Closure", 2, .90);
                else if (r < .58)
                    Shock($"Currency shock · {nation}", "Depreciation raises domestic prices and reduces demand for imports.", nation, "Currency", months, .30);
                else if (r < .71)
                    Shock($"Customs inspections · {nation}", "Border scrutiny delays international cargo. A freight accord can reduce waits.", nation, "Customs", months, .55);
                else if (r < .84 && Cities.Any(c => !c.Created && c.Country == nation && c.PortAtStart))
                    Shock($"Port strike · {nation}", "Maritime capacity falls and ships wait longer for berths.", nation, "Strike", 2, .62);
                else if (r < .9)
                    Shock($"Transit agreement · {nation}", "Streamlined customs order processing reduces international handling delays.", nation, "Accord", months + 3, .42);
                else
                    Shock($"Fuel embargo · {nation}", "New cross-border movements of crude, refined fuels and gas are restricted.", nation, "Embargo", months, 1);
            }
        }
        OilIndex = (1 + .12 * Math.Sin(FiscalMonths * .104) + .05 * Math.Cos(FiscalMonths * .25)) * (1 - .17 * transition);
        foreach (var e in Incidents) if (e.Kind == "Oil") OilIndex *= 1 + e.Severity;
        foreach (var c in Cities)
        {
            c.Yield = 1; c.Unrest = 0; c.Exchange = 1;
            foreach (var e in Incidents)
            {
                if (e.Country != c.Country) continue;
                if (e.Kind == "Drought") c.Yield -= e.Severity;
                if (e.Kind == "Currency") c.Exchange += e.Severity;
                if (e.Kind is "Closure" or "Flood" or "Embargo") c.Unrest += e.Severity;
            }
        }
    }

    private void SetGoals()
    {
        Goals = new List<Goal>
        {
            new() { Title = "First freight", Text = "Carry 10,000 tonnes across your services.", Reward = 400000 },
            new() { Title = "Branch out", Text = "Operate three routes.", Reward = 1250000 },
            new() { Title = "Railway builder", Text = "Operate 1,500 km of railway.", Reward = 3100000 },
            new() { Title = "Beyond the border", Text = "Run two international services.", Reward = 1650000 },
            new() { Title = "A cleaner fleet", Text = "Electrify three railways.", Reward = 2000000 },
            new() { Title = "From farm to quay", Text = "Operate four transport modes.", Reward = 2250000 },
            new() { Title = "Industrial partner", Text = "Serve four factory towns with company stations.", Reward = 1600000 },
            new() { Title = "The long haul", Text = "Deliver 10 million tonnes.", Reward = 5000000 },
            new() { Title = "Continental carrier", Text = "Connect ten African countries with company routes.", Reward = 7500000 },
            new() { Title = "A lasting enterprise", Text = "Remain in business for 200 years.", Reward = 10000000 }
        };
    }

    private void CheckGoals()
    {
        var live = Links.Where(l => l.Owned && l.Active && l.Capacity > 0).ToArray();
        var places = live.SelectMany(l => new[] { Cities[l.EndA], Cities[l.EndB] }).Distinct().ToArray();
        double[] marks = {
            LifetimeTonnes / 10000, live.Length / 3.0, RailKm / 1500,
            live.Count(l => Cities[l.EndA].Country != Cities[l.EndB].Country) / 2.0, ElectricCount / 3.0,
            live.Select(l => l.Mode).Distinct().Count() / 4.0,
            places.Count(c => c.Station && c.Factory) / 4.0, LifetimeTonnes / 10000000,
            places.Where(c => !c.Overseas).Select(c => c.Country).Distinct().Count() / 10.0, FiscalMonths / 2400.0
        };
        for (int i = 0; i < Goals.Count; i++)
        {
            var g = Goals[i];
            if (g.Done) continue;
            g.Progress = Math.Min(1, marks[i]);
            if (g.Progress < 1) continue;
            g.Done = true;
            Cash += g.Reward;
            Report($"Milestone • {g.Title}", $"The development fund awarded ${g.Reward:N0}. {g.Text}");
        }
    }
}
