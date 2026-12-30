using System;
using System.Collections.Generic;
using System.Linq;

namespace AfricaSim;

public sealed partial class Campaign
{
    private static double Distance(double lon1, double lat1, double lon2, double lat2)
    {
        const double d = Math.PI / 180;
        double x = Math.Sin((lat2 - lat1) * d * .5), y = Math.Sin((lon2 - lon1) * d * .5);
        return 12742 * Math.Asin(Math.Sqrt(Math.Min(1, x * x + Math.Cos(lat1*d) * Math.Cos(lat2*d) * y * y)));
    }

    private static double Length(City a, City b, List<double[]> via)
    {
        double x = a.Lon, y = a.Lat, km = 0;
        if (via != null) foreach (var p in via)
        {
            if (p.Length != 2 || Math.Abs(p[0]) > 180 || Math.Abs(p[1]) > 90) return double.NaN;
            km += Distance(x, y, p[0], p[1]);
            x = p[0]; y = p[1];
        }
        return km + Distance(x, y, b.Lon, b.Lat);
    }

    private void InitializeLink(Link l, int id)
    {
        l.Id = id;
        l.EndA = _index[l.A]; l.EndB = _index[l.B];
        var a = Cities[l.EndA]; var b = Cities[l.EndB];
        l.Km = Math.Max(1, Length(a, b, l.Via));
        l.Rival = Firms[id % Firms.Length];
        l.Rate = .9 + .2 * Random();
        (l.Equipment, l.Units, l.Departures) = l.Mode switch {
            "Rail" => ("Diesel freight set", 3, 18),
            "Sea" => ("Freighter", 3, 4),
            "Air" => ("Cargo aircraft", 2, 20),
            "Pipe" => ("Pump station", 2, 28),
            _ => ("Truck fleet", 4, 230)
        };
        if (l.Mode == "Rail")
        {
            if (l.ReadyDays == 0) a.Rail = b.Rail = true;
            // One representative gauge for each corridor. A load crossing
            // between incompatible systems must pay and wait for transfer.
            l.Gauge = a.Country switch
            {
                "Kenya" when l.A == "Voi" || l.B == "Voi" || l.B == "Naivasha" || l.A == "Naivasha" => "1,435 mm",
                "Tanzania" when l.A == "Mbeya" || l.B == "Mbeya" => "1,067 mm",
                "Nigeria" when l.A == "Abuja" || l.B == "Abuja" => "1,435 mm",
                "South Africa" or "Zambia" or "Zimbabwe" or "Botswana" or "Mozambique" or "Namibia" or "Angola" or "DR Congo"
                    or "Congo" or "Ghana" or "Nigeria" or "Sudan" or "Eswatini" or "Malawi" => "1,067 mm",
                "Senegal" or "Uganda" or "Cameroon" or "Ivory Coast" or "Burkina Faso" or "Madagascar" or "Mali" or
                    "Kenya" or "Tanzania" or "Tunisia" => "1,000 mm",
                _ => "1,435 mm"
            };
        }
        l.MaxDepartures = Frequency(l);
        l.Departures = Math.Min(l.Departures, l.MaxDepartures);
    }

    private static int Frequency(Link l, int extra = 0)
    {
        double km = l.Km, m = l.Level * .18 + .82;
        int units = l.Units + extra;
        return l.Mode switch {
            "Pipe" => 30,
            "Rail" => Math.Clamp((int)(units * 16 * m / (.55 + km / (l.Electrified ? 975 : 720))), 1, 90 * l.Level),
            "Sea" => Math.Clamp((int)(units * 15 * m / (1.4 + km / 675)), 1, 36 * l.Level),
            "Air" => Math.Clamp((int)(units * 15 * m / (.33 + km / 8000)), 1, 120 * l.Level),
            _ => Math.Clamp((int)(units * 160 * m / (.4 + km / 500)), 1, 540 * l.Level)
        };
    }

    private static Quote No(string why) => new() { Message = why };
    private Quote Offer(double cost, string message, int days = 0, int id = -1)
    {
        if (Ended) return No("The campaign has ended.");
        var q = new Quote { Ok = true, Cost = Math.Round(cost), Message = message, Days = days, Id = id };
        if (cost > 0 && Cash < q.Cost)
        {
            q.Ok = false;
            q.Message = $"Need ${q.Cost - Cash:N0} more. Borrow or earn the difference.";
        }
        return q;
    }

    private void Assign(Link l)
    {
        l.Owned = true;
        l.Rival = Company;
        if (l.CostBasis <= 0) l.CostBasis = Math.Min(8000000, 900000 + 2700 * l.Km);
        Assets += l.CostBasis;
        CountAdded++;
    }

    public Quote Build(string a, string b, string mode, List<double[]> via = null, bool commit = false, bool reuse = false)
    {
        if (!_index.TryGetValue(a, out int ai) || !_index.TryGetValue(b, out int bi) || a == b) return No("Select two different terminals.");
        if (mode is not ("Rail" or "Road" or "Air" or "Sea" or "Pipe")) return No("Unknown mode.");
        if (Links.Any(l => l.Mode == mode && ((l.A == a && l.B == b) || (l.A == b && l.B == a))))
            return No("This route already exists. Buy the concession or upgrade it.");
        var first = Cities[ai]; var last = Cities[bi];
        if (first.Overseas && last.Overseas) return No("Choose an African endpoint.");
        if ((first.Overseas || last.Overseas) && mode is not ("Sea" or "Air")) return No("Use sea or air to reach overseas hubs.");
        if (mode == "Sea" && (!first.Port || !last.Port)) return No("Build a port at both ends first.");
        if (mode == "Air" && (!first.Airport || !last.Airport)) return No("Both endpoints need an airport.");
        double km = Length(first, last, via);
        if (!double.IsFinite(km) || km < .5 || km > 50000) return No("Invalid alignment.");
        double terrain = Survey.For(first,last,via,mode).Factor;
        reuse=reuse && mode is "Rail" or "Road";
        // A mapped right of way still requires renewal, access rights and terminals.
        // The campaign budgets the company's share of capital in constant dollars.
        double rehabilitation=reuse?(mode=="Rail"?.64:.52):1;
        int waitA = mode == "Rail" ? StationDays(first) : 0;
        int waitB = mode == "Rail" ? StationDays(last) : 0;
        var (cost, days) = mode switch {
            "Rail" => (1900000 + km * terrain * 19400*rehabilitation + (!first.Station && waitA == 0 ? 700000*Survey.SiteFactor(first.Lon,first.Lat,"Station") : 0) + (!last.Station && waitB == 0 ? 700000*Survey.SiteFactor(last.Lon,last.Lat,"Station") : 0), 25 + km / 2.9),
            "Road" => (350000 + km * terrain * 4100*rehabilitation, 9 + km / 6),
            "Pipe" => (1850000 + km * terrain * 14300, 20 + km / 4.5),
            "Air" => (2900000 + km * 385, 12 + km / 200),
            _ => (4600000 + km * 610, 20 + km / 270)
        };
        days *= 1 + .55 * (terrain - 1);
        if(reuse)days*=.78;
        if (first.Country != last.Country) { days += 12; cost *= 1.075; }
        days = Math.Max(days, Math.Max(waitA, waitB));
        string note = mode switch {
            "Rail" => "Includes a freight set and station access.",
            "Sea" => "Includes berth rights and ships.",
            "Pipe" => "For fuel, crude and gas only.",
            "Air" => "For high-value goods and perishables.",
            _ => "Includes a dedicated trucking fleet."
        };
        if(reuse)note+=$" Mapped corridor rehabilitation reduces linear costs by {1-rehabilitation:0%}.";
        Quote quote = Offer(cost, $"{km:N0} km. {note}", (int)Math.Ceiling(days), Links.Count);
        quote.Km = km;
        if (commit && quote.Ok)
        {
            var l = new Link { A = a, B = b, Mode = mode, Via = via?.Select(p => p.ToArray()).ToList() ?? new(),
                ReadyDays = quote.Days, Status = "Building", CostBasis = quote.Cost, PlayerBuilt=true, TracedRoute=reuse };
            InitializeLink(l, Links.Count);
            l.Rate = 1;
            if (mode == "Rail") l.Gauge = "1,435 mm";
            Links.Add(l);
            Assign(l);
            Cash -= quote.Cost;
            Preview();
            Report($"{mode} project started", $"{a} to {b} opens in {quote.Days} days. New cargo bids at the next monthly auction after opening.");
        }
        return quote;
    }

    private Link Owned(int id) => id >= 0 && id < Links.Count && Links[id].Owned && !Ended ? Links[id] : null;
    private static double UnitPrice(Link l) => l.Mode switch {
        "Rail" => 880000, "Pipe" => 1150000, "Sea" => 2800000, "Air" => 2100000, _ => 185000
    };

    public Quote Acquire(int linkId, bool commit = false)
    {
        if (linkId < 0 || linkId >= Links.Count || Links[linkId].Owned) return No("Select an independent operator.");
        Link l = Links[linkId];
        if (l.ReadyDays > 0) return No("This line has not opened for freight.");
        double price = Math.Min(45000000, UnitPrice(l) * .45 * l.Units + l.Km * 210 + Math.Max(0,l.Profit) * 11);
        Quote q = Offer(price, $"Take over {l.Rival}'s equipment and contracts on this service.", 0, linkId);
        if (commit && q.Ok)
        {
            Cash -= q.Cost; l.CostBasis = q.Cost;
            Assign(l); Preview();
            Report("Concession awarded", $"You operate the {l.Mode.ToLowerInvariant()} service between {l.A} and {l.B}.");
        }
        return q;
    }

    public Quote Upgrade(int linkId, bool commit = false)
    {
        var l = Owned(linkId);
        if (l == null || l.ReadyDays > 0 || l.Level >= 5) return No("Own an open line below level 5 with no work pending.");
        string change = l.Mode switch { "Rail" => "Passing capacity and heavier trains", "Sea" => "Deep berth and crane upgrades",
            "Pipe" => "Higher throughput", "Air" => "Better cargo handling", _ => "Wider lanes and stronger bridges" };
        var ground=Survey.For(Cities[l.EndA],Cities[l.EndB],l.Via,l.Mode);
        double factor=1+.45*(ground.Factor-1);
        Quote q = Offer((UnitPrice(l) * 1.2 + l.Km * (l.Mode == "Rail" ? 4500 : 650)*factor) * l.Level, change + ". Service continues during work."+(factor>1?$" Terrain adds {factor-1:P1} to line works.":""), (int)Math.Ceiling((10 + 13 * l.Level)*factor), linkId);
        if (commit && q.Ok)
        {
            Cash -= q.Cost; l.CostBasis += q.Cost; Assets += q.Cost;
            l.ReadyDays = q.Days; l.PendingLevel = l.Level + 1;
            l.Status = "Upgrading";
        }
        return q;
    }

    public Quote BuyUnit(int linkId, bool commit = false)
    {
        var l = Owned(linkId);
        if (l == null || l.Units >= 60 || l.ReadyDays > 0) return No("Select an open service below 60 units.");
        // A long ocean rotation can require more than one vessel.
        int needed = 1;
        while (l.Mode != "Pipe" && needed + l.Units <= 60 && Frequency(l, needed) == l.MaxDepartures) needed++;
        if (needed + l.Units > 60) return No("Current infrastructure is full. Upgrade the route first.");
        Quote q = Offer(UnitPrice(l) * needed, needed == 1 ?
            $"Add a {l.Equipment.ToLowerInvariant()} and expand scheduled capacity." : $"Add {needed} units for another departure each month.", 0, linkId);
        if (commit && q.Ok)
        {
            Cash -= q.Cost; l.CostBasis += q.Cost; Assets += q.Cost;
            l.Units += needed;
            int max = Frequency(l);
            l.Departures += max - l.MaxDepartures;
            l.MaxDepartures = max;
        }
        return q;
    }

    public Quote Maintain(int linkId, bool commit = false)
    {
        var l = Owned(linkId);
        if (l == null || l.Condition >= 99.99) return No("No repairs required.");
        Quote q = Offer(UnitPrice(l) * l.Units * .003 * (100 - l.Condition), "Restore equipment to 100% for the next booking round.", 0, linkId);
        if (commit && q.Ok) { Cash -= q.Cost; Fiscal.Costs += q.Cost; l.Condition = 100; }
        return q;
    }

    public Quote Electrify(int linkId, bool commit = false)
    {
        var l = Owned(linkId);
        if (l == null || l.Mode != "Rail" || l.ReadyDays > 0 || l.Electrified) return No("Select an open diesel railway.");
        Quote q = Offer(900000 + 6900 * l.Km, "Convert the fleet to electric traction. Cut fuel exposure, emissions and journey time.", 0, linkId);
        if (commit && q.Ok)
        {
            Cash -= q.Cost; Assets += q.Cost; l.CostBasis += q.Cost;
            l.Electrified = true; l.Equipment = "Electric freight set";
            l.MaxDepartures = Frequency(l);
            Preview();
        }
        return q;
    }

    public void SetService(int linkId, int departures, bool autoMaintain)
    {
        Link l = Owned(linkId);
        if (l == null) return;
        l.Departures = Math.Clamp(departures, 1, l.MaxDepartures);
        l.AutoMaintain = autoMaintain;
    }
    public void SetRate(int linkId, double multiplier)
    {
        Link l = Owned(linkId);
        if (l != null && double.IsFinite(multiplier)) l.Rate = Math.Clamp(multiplier, .50, 2);
    }
    public void SetActive(int linkId, bool active)
    {
        Link l = Owned(linkId);
        if (l == null) return;
        l.Active = active;
        if (l.ReadyDays == 0) l.Status = active ? "Opening next month" : "Suspended";
    }

    private void BuildDay()
    {
        foreach (Link l in Links)
        {
            if (l.ReadyDays <= 0 || --l.ReadyDays > 0) continue;
            if (l.PendingVia != null) { FinishRealignment(l); continue; }
            if (l.PendingLevel > 0)
            {
                l.Level = l.PendingLevel; l.PendingLevel = 0;
                l.MaxDepartures = Frequency(l);
            }
            else if (l.Mode == "Rail")
            {
                Cities[l.EndA].Rail = Cities[l.EndB].Rail = true;
                if (l.Owned)
                {
                    foreach (var site in new[] { Cities[l.EndA], Cities[l.EndB] })
                        if (!site.Station) site.Station = site.AddedStation = true;
                }
            }
            l.Status = "Open";
            Report(l.Mode + " ready", $"{l.A} to {l.B} is ready for the next monthly freight auction.");
            Preview();
        }
        for (int i = Projects.Count - 1; i >= 0; i--)
        {
            Project p = Projects[i];
            if (--p.Days > 0) continue;
            CompleteFacility(p);
            Projects.RemoveAt(i);
        }
    }

    public Quote Loan(double amount, bool commit = false)
    {
        amount = Math.Round(amount);
        if (!double.IsFinite(amount) || amount == 0) return No("Enter a loan amount.");
        if (amount < -Debt) return No("Repayment exceeds your debt.");
        if (amount > 0 && Debt + amount > CreditLimit) return No("Credit limit reached.");
        Quote q = Offer(-amount, amount > 0 ? $"Variable loan at {InterestRate:P1} per year." : "Reduce outstanding principal.");
        if (q.Ok && commit) { Cash -= q.Cost; Debt -= q.Cost; Preview(); }
        return q;
    }

    public Quote Pact(string country, bool commit = false)
    {
        if (country == null || !Cities.Any(c => c.Country == country)) return No("Unknown country.");
        if (Pacts.TryGetValue(country, out var expiry) && expiry > Date) return No($"Access secured until {expiry:MMM yyyy}.");
        Quote q = Offer(650000, "Five years of expedited freight clearance and reduced border friction on your services.");
        if (q.Ok && commit)
        {
            Cash -= q.Cost; Fiscal.Costs += q.Cost;
            Pacts[country] = Date.AddYears(5);
            Report("Freight accord", $"{country} offers expedited clearance to your services for five years. Closures and embargoes still apply.");
        }
        return q;
    }

    public Quote SetInsurance(bool on, bool commit = false)
    {
        Quote q = Offer(0, on ? $"Cover disruption costs and breakdowns for ${Math.Max(6500, Assets * .00065):N0} per month." : "Cancel disruption coverage.");
        if (q.Ok && commit) { Insured = on; Preview(); }
        return q;
    }
}
